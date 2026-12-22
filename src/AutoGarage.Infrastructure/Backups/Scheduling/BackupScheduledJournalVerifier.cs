
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed record BackupScheduledJournalAssessment(
    Guid IntendedBackupHistoryId,
    string Classification,
    bool IsFinalized,
    bool RequiresManualReview,
    string Message);

internal sealed class BackupScheduledJournalVerifier
{
    private readonly SqlBackupRecoveryJournal _journal;
    private readonly SqlBackupConnectionFactory _connectionFactory;


    public BackupScheduledJournalVerifier(
        SqlBackupRecoveryJournal journal,
        SqlBackupConnectionFactory connectionFactory)
    {
        _journal = journal
            ?? throw new ArgumentNullException(nameof(journal));

        _connectionFactory = connectionFactory
            ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    internal BackupScheduledJournalAssessment Inspect(
        Guid intendedBackupHistoryId,
        CancellationToken cancellationToken = default)
    {
        if (intendedBackupHistoryId == Guid.Empty)
        {
            throw new ArgumentException(
                "Intended backup ID is required.",
                nameof(intendedBackupHistoryId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var records = _journal.Inspect();

        if (records.Select(x => x.OperationId)
            .Distinct()
            .Count() != records.Count)
        {
            throw new InvalidDataException(
                "Duplicate SQL backup operations detected.");
        }

        if (records.Select(x => x.BackupFileName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() != records.Count)
        {
            throw new InvalidDataException(
                "Duplicate SQL backup filenames detected.");
        }

        var expectedFileName =
            $"{intendedBackupHistoryId:N}.bak";

        var matching = records
            .Where(x => string.Equals(
                x.BackupFileName,
                expectedFileName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (matching.Length == 0)
        {
            return new BackupScheduledJournalAssessment(
                intendedBackupHistoryId,
                "MissingJournal",
                false,
                true,
                "No SQL backup recovery journal matches " +
                "the reserved backup ID.");
        }

        if (matching.Length != 1)
        {
            throw new InvalidDataException(
                "Ambiguous SQL backup recovery journal.");
        }

        var record = matching[0];

        var expectedDatabaseName = _connectionFactory.DatabaseName;

        if (!string.Equals(
            record.DatabaseName,
            expectedDatabaseName,
            StringComparison.OrdinalIgnoreCase))
        {
            return new BackupScheduledJournalAssessment(
                intendedBackupHistoryId,
                "DatabaseMismatch",
                false,
                true,
                "SQL recovery journal database does not match " +
                "the configured backup target.");
        }


        var anotherUnresolved = records.Any(x =>
            x.OperationId != record.OperationId &&
            x.State is
                SqlBackupJournalState.Pending or
                SqlBackupJournalState.Recovering or
                SqlBackupJournalState.Finalizing);

        if (anotherUnresolved)
        {
            return new BackupScheduledJournalAssessment(
                intendedBackupHistoryId,
                "OtherUnresolvedOperation",
                false,
                true,
                "Another SQL backup operation requires recovery.");
        }

        var classification = record.State switch
        {
            SqlBackupJournalState.Pending
                => "JournalPending",

            SqlBackupJournalState.Completed
                => "JournalCompletedNotFinalized",

            SqlBackupJournalState.Recovering
                => "JournalRecovering",

            SqlBackupJournalState.Resolved
                => "JournalResolved",

            SqlBackupJournalState.Finalizing
                => "JournalFinalizing",

            SqlBackupJournalState.Finalized
                => "JournalFinalized",

            _ => "UnknownJournalState"
        };

        var finalized =
            record.State == SqlBackupJournalState.Finalized;

        return new BackupScheduledJournalAssessment(
            intendedBackupHistoryId,
            classification,
            finalized,
            true,
            finalized
                ? "SQL journal is finalized. Catalog and " +
                  "encrypted package require independent verification."
                : "SQL journal is not finalized. " +
                  "Do not automatically retry or complete the run.");
    }
}
