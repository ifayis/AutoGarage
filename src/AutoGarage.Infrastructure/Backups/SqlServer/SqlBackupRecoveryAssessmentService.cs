
namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupRecoveryAssessmentService
{
    private readonly SqlBackupRecoveryJournal _journal;
    private readonly SqlStagingRecoveryInspector _inspector;

    private readonly Func<
        SqlBackupExecutionIdentity,
        Task<SqlBackupTerminationStatus>> _confirmTermination;

    private readonly string _mutexName;

    internal SqlBackupRecoveryAssessmentService(
        SqlBackupRecoveryJournal journal,
        SqlStagingRecoveryInspector inspector,
        Func<SqlBackupExecutionIdentity,
            Task<SqlBackupTerminationStatus>> confirmTermination,
        string mutexName =
            SqlBackupCrossProcessLock.DefaultMutexName)
    {
        _journal = journal ??
            throw new ArgumentNullException(nameof(journal));

        _inspector = inspector ??
            throw new ArgumentNullException(nameof(inspector));

        _confirmTermination = confirmTermination ??
            throw new ArgumentNullException(
                nameof(confirmTermination));

        ArgumentException.ThrowIfNullOrWhiteSpace(mutexName);
        _mutexName = mutexName;
    }

    internal async Task<SqlBackupRecoveryAssessment> AssessAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var mutex =
            await SqlBackupCrossProcessLock.AcquireAsync(
                _mutexName,
                cancellationToken);

        // Both inspections are read-only and fail closed
        // if directories are missing or corrupted.
        var records = _journal.Inspect();
        var staging = _inspector.Inspect();

        // Unexpected entries require investigation,
        // regardless of journal state.
        if (staging.Entries.Any(x =>
                x.Kind != SqlStagingEntryKind.CandidateBackup))
        {
            return new SqlBackupRecoveryAssessment(
                null,
                SqlBackupRecoveryAssessmentStatus
                    .UnexpectedStagingEntry,
                "Unexpected entry found in SQL staging.");
        }

        // Reject duplicate/ambiguous ownership.
        if (records.Select(x => x.OperationId)
                .Distinct().Count() != records.Count ||
            records.Select(x => x.BackupFileName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != records.Count)
        {
            throw new InvalidDataException(
                "Duplicate recovery journal ownership.");
        }

        // Every existing backup must be represented
        // by exactly one corresponding journal record.
        foreach (var entry in staging.Entries)
        {
            var matches = records.Where(x =>
                string.Equals(
                    x.BackupFileName,
                    entry.Name,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (matches.Length != 1 ||
                matches[0].State ==
                    SqlBackupJournalState.Resolved)
            {
                return new SqlBackupRecoveryAssessment(
                    null,
                    SqlBackupRecoveryAssessmentStatus
                        .RequiresAdministratorReview,
                    "Unowned or unresolved plaintext file.");
            }
        }

        // Completed records must retain the plaintext
        // file until Phase 6 records its secure handoff.
        foreach (var completed in records.Where(x =>
                     x.State ==
                         SqlBackupJournalState.Completed))
        {
            if (!staging.Entries.Any(x =>
                    string.Equals(
                        x.Name,
                        completed.BackupFileName,
                        StringComparison.OrdinalIgnoreCase)))
            {
                return new SqlBackupRecoveryAssessment(
                    completed.OperationId,
                    SqlBackupRecoveryAssessmentStatus
                        .RequiresAdministratorReview,
                    "Completed backup file is missing.");
            }
        }

        var unresolved = records.Where(x =>
                x.State == SqlBackupJournalState.Pending ||
                x.State == SqlBackupJournalState.Recovering)
            .ToArray();

        if (unresolved.Length > 1)
        {
            return new SqlBackupRecoveryAssessment(
                null,
                SqlBackupRecoveryAssessmentStatus
                    .RequiresAdministratorReview,
                "Multiple unresolved backup operations.");
        }

        if (unresolved.Length == 0)
        {
            return new SqlBackupRecoveryAssessment(
                null,
                SqlBackupRecoveryAssessmentStatus.Clean,
                "No unresolved recovery operations detected.");
        }

        var record = unresolved[0];

        var identity =
            _journal.ReadExecutionIdentity(
                record.OperationId);

        if (identity is null)
        {
            return new SqlBackupRecoveryAssessment(
                record.OperationId,
                SqlBackupRecoveryAssessmentStatus
                    .MissingExecutionIdentity,
                "Recovery record has no SQL execution identity.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        SqlBackupTerminationStatus terminationStatus;

        try
        {
            terminationStatus = await _confirmTermination(
                identity.ToSqlIdentity());
        }
        catch (Exception exception)
            when (exception is not OperationCanceledException)
        {
            return new SqlBackupRecoveryAssessment(
                record.OperationId,
                SqlBackupRecoveryAssessmentStatus
                    .TerminationNotConfirmed,
                "Independent SQL termination verification failed.");
        }

        if (terminationStatus !=
            SqlBackupTerminationStatus.Confirmed)
        {
            return new SqlBackupRecoveryAssessment(
                record.OperationId,
                SqlBackupRecoveryAssessmentStatus
                    .TerminationNotConfirmed,
                "SQL termination was not confirmed: " +
                terminationStatus);
        }

        return new SqlBackupRecoveryAssessment(
            record.OperationId,
            SqlBackupRecoveryAssessmentStatus
                .RequiresAdministratorReview,
            "SQL termination confirmed. Ownership and " +
            "administrator authorization are still required.");
    }
}
