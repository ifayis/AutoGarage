
namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupRecoveryCoordinator
{
    private readonly SqlBackupRecoveryJournal _journal;
    private readonly SqlStagingRecoveryInspector _inspector;

    private readonly Func<
        SqlBackupExecutionIdentity,
        Task<SqlBackupTerminationStatus>> _confirmTermination;

    private readonly Func<string, Task> _deleteOwnedFile;

    private readonly string _mutexName;

    internal SqlBackupRecoveryCoordinator(
        SqlBackupRecoveryJournal journal,
        SqlStagingRecoveryInspector inspector,
        Func<SqlBackupExecutionIdentity,
            Task<SqlBackupTerminationStatus>> confirmTermination,
        Func<string, Task> deleteOwnedFile,
        string mutexName = SqlBackupCrossProcessLock.DefaultMutexName)
    {
        _journal = journal ??
            throw new ArgumentNullException(nameof(journal));

        _inspector = inspector ??
            throw new ArgumentNullException(nameof(inspector));

        _confirmTermination = confirmTermination ??
            throw new ArgumentNullException(
                nameof(confirmTermination));

        _deleteOwnedFile = deleteOwnedFile ??
            throw new ArgumentNullException(
                nameof(deleteOwnedFile));

        ArgumentException.ThrowIfNullOrWhiteSpace(mutexName);

        _mutexName = mutexName;
    }

    internal async Task RecoverAsync(
        Guid operationId,
        CancellationToken cancellationToken = default)
    {
        if (operationId == Guid.Empty)
            throw new ArgumentException(
                "Invalid recovery operation ID.",
                nameof(operationId));

        cancellationToken.ThrowIfCancellationRequested();

        using var crossProcessLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                _mutexName,
                cancellationToken);

        var records = _journal.Inspect();
        var staging = _inspector.Inspect();

        var matching = records
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matching.Length != 1)
        {
            throw new InvalidOperationException(
                "Recovery operation is missing or ambiguous.");
        }

        var record = matching[0];

        if (record.State != SqlBackupJournalState.Pending &&
            record.State != SqlBackupJournalState.Recovering)
        {
            throw new InvalidOperationException(
                "Operation is not recoverable in its current state.");
        }

        if (records.Any(x =>
                x.OperationId != operationId &&
                (x.State == SqlBackupJournalState.Pending ||
                 x.State == SqlBackupJournalState.Recovering)))
        {
            throw new InvalidOperationException(
                "Multiple unresolved SQL backup operations exist.");
        }

        foreach (var entry in staging.Entries)
        {
            if (entry.Kind !=
                SqlStagingEntryKind.CandidateBackup)
            {
                throw new InvalidDataException(
                    "Unexpected staging entry: " + entry.Name);
            }

            var owners = records
                .Where(x => string.Equals(
                    x.BackupFileName,
                    entry.Name,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (owners.Length != 1 ||
                owners[0].State == SqlBackupJournalState.Resolved)
            {
                throw new InvalidOperationException(
                    "Unowned or ambiguous staging file: " +
                    entry.Name);
            }
        }

        var files = staging.Entries
            .Where(x =>
                string.Equals(
                    x.Name,
                    record.BackupFileName,
                    StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (files.Length != 1 ||
            files[0].Kind != SqlStagingEntryKind.CandidateBackup)
        {
            throw new InvalidOperationException(
                "The owned plaintext staging file is " +
                "missing or cannot be uniquely identified.");
        }

        var backupPath = files[0].FullPath;

        var persisted =
            _journal.ReadExecutionIdentity(operationId);

        if (persisted is null)
        {
            throw new InvalidOperationException(
                "SQL execution identity is unavailable. " +
                "Automatic recovery is prohibited.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        var status = await _confirmTermination(
            persisted.ToSqlIdentity());

        if (status != SqlBackupTerminationStatus.Confirmed)
        {
            throw new InvalidOperationException(
                "Independent SQL termination verification " +
                "did not confirm completion: " + status);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var secondInspection = _inspector.Inspect();

        var secondFiles = secondInspection.Entries
            .Where(x => string.Equals(
                x.Name,
                record.BackupFileName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (secondInspection.Entries.Count !=
                staging.Entries.Count ||
            secondFiles.Length != 1 ||
            secondFiles[0].Kind !=
                SqlStagingEntryKind.CandidateBackup ||
            !string.Equals(
                secondFiles[0].FullPath,
                backupPath,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Staging changed during recovery verification.");
        }

        if (record.State == SqlBackupJournalState.Pending)
        {
            _journal.MarkRecovering(operationId);
        }

        await _deleteOwnedFile(backupPath);

        try
        {
            File.GetAttributes(backupPath);

            throw new IOException(
                "Plaintext file remains after cleanup. " +
                "Recovery will remain unresolved.");
        }
        catch (FileNotFoundException)
        {
        }

        _journal.MarkResolved(operationId);
    }
}
