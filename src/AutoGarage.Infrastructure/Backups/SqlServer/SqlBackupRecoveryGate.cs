
using System;
using System.IO;
using System.Linq;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupRecoveryGate
{
    private readonly SqlBackupRecoveryJournal _journal;
    private readonly SqlStagingRecoveryInspector _inspector;

    internal SqlBackupRecoveryGate(
        SqlBackupRecoveryJournal journal,
        SqlStagingRecoveryInspector inspector)
    {
        _journal = journal ??
            throw new ArgumentNullException(nameof(journal));

        _inspector = inspector ??
            throw new ArgumentNullException(nameof(inspector));
    }

    public void RequireSafeToStart()
    {
        var records = _journal.Inspect();
        var staging = _inspector.Inspect();

        if (records.Any(x =>
                x.State == SqlBackupJournalState.Pending ||
                x.State == SqlBackupJournalState.Recovering ||
                x.State == SqlBackupJournalState.Finalizing))
        {
            throw new InvalidOperationException(
                "An unresolved SQL backup journal entry exists. " +
                "Manual recovery verification is required.");
        }

        if (records.Select(x => x.OperationId)
            .Distinct()
            .Count() != records.Count)
        {
            throw new InvalidDataException(
                "Duplicate SQL backup operation records detected.");
        }

        if (records.Select(x => x.BackupFileName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() != records.Count)
        {
            throw new InvalidDataException(
                "Multiple journal entries reference the same backup.");
        }

        foreach (var entry in staging.Entries)
        {
            if (entry.Kind !=
                SqlStagingEntryKind.CandidateBackup)
            {
                throw new InvalidDataException(
                    "Unexpected SQL staging entry detected: " +
                    entry.Name);
            }

            var matchingRecords = records
                .Where(x =>
                    string.Equals(
                        x.BackupFileName,
                        entry.Name,
                        StringComparison.OrdinalIgnoreCase) &&
                    x.State == SqlBackupJournalState.Completed)
                .ToArray();

            if (matchingRecords.Length != 1)
            {
                throw new InvalidOperationException(
                    "Unowned or unresolved plaintext backup: " +
                    entry.Name);
            }
        }


        foreach (var record in records)
        {
            if (record.State != SqlBackupJournalState.Completed)
                continue;

            var matchingFiles = staging.Entries
                .Where(x =>
                    x.Kind == SqlStagingEntryKind.CandidateBackup &&
                    string.Equals(
                        x.Name,
                        record.BackupFileName,
                        StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (matchingFiles.Length != 1)
            {
                throw new InvalidOperationException(
                    "A completed SQL backup journal record has " +
                    "no corresponding plaintext staging file: " +
                    record.BackupFileName);
            }
        }
    }
}
