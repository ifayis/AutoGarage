
using AutoGarage.Infrastructure.Backups.Restore;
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

    internal void RequireSafeForRestore(
        string restoreBackupPath,
        OfflineRestoreJournal restoreJournal)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            restoreBackupPath);
        ArgumentNullException.ThrowIfNull(restoreJournal);

        var restore = restoreJournal.Inspect()
            ?? throw new InvalidOperationException(
                "Offline restore journal is missing.");

        var expectedFileName =
            $"{restore.BackupHistoryId:N}.bak";

        if (restore.State != "Executing" ||
            restore.RecoveryBackupId is null ||
            restore.RecoveryBackupId == Guid.Empty ||
            restore.RecoveryBackupId == restore.BackupHistoryId ||
            string.IsNullOrWhiteSpace(
                restore.RecoveryPackageSha256) ||
            restore.RecoveryPackageSha256.Length != 64 ||
            restore.RecoveryPackageSizeBytes is null or <= 0 ||
            !string.Equals(
                Path.GetFileName(restoreBackupPath),
                expectedFileName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Valid executing restore state and " +
                "recovery backup evidence are required.");
        }

        var records = _journal.Inspect();
        var staging = _inspector.Inspect();

        if (records.Any(x =>
            x.State is
                SqlBackupJournalState.Pending or
                SqlBackupJournalState.Recovering or
                SqlBackupJournalState.Finalizing))
        {
            throw new InvalidOperationException(
                "Unresolved SQL backup recovery state.");
        }

        if (records.Select(x => x.OperationId)
            .Distinct().Count() != records.Count ||
            records.Select(x => x.BackupFileName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() != records.Count)
        {
            throw new InvalidDataException(
                "Ambiguous SQL backup journal records.");
        }

        var restoreFiles = staging.Entries
            .Where(x => string.Equals(
                x.Name,
                expectedFileName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (restoreFiles.Length != 1 ||
            restoreFiles[0].Kind !=
                SqlStagingEntryKind.CandidateBackup)
        {
            throw new InvalidOperationException(
                "Expected restore staging file is missing " +
                "or is not a valid backup candidate.");
        }

        // A finalized historical backup can share its original
        // filename with a subsequently decrypted restore file.
        var matchingBackupRecords = records
            .Where(x => string.Equals(
                x.BackupFileName,
                expectedFileName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (matchingBackupRecords.Length > 1)
        {
            throw new InvalidOperationException(
                "Multiple SQL backup journal entries reference " +
                "the restore staging file.");
        }

        if (matchingBackupRecords.Length == 1)
        {
            var historicalRecord = matchingBackupRecords[0];

            if (historicalRecord.State !=
                SqlBackupJournalState.Finalized)
            {
                throw new InvalidOperationException(
                    "Restore staging conflicts with a non-finalized " +
                    "SQL backup journal entry.");
            }

            if (!string.Equals(
                    historicalRecord.DatabaseName,
                    restore.TargetDatabase,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Historical backup journal database does not " +
                    "match the restore target database.");
            }
        }

        foreach (var entry in staging.Entries)
        {
            if (entry.Kind !=
                SqlStagingEntryKind.CandidateBackup)
            {
                throw new InvalidDataException(
                    "Unexpected staging entry: " + entry.Name);
            }

            if (string.Equals(
                entry.Name,
                expectedFileName,
                StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var matches = records.Where(x =>
                x.State == SqlBackupJournalState.Completed &&
                string.Equals(
                    x.BackupFileName,
                    entry.Name,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (matches.Length != 1)
            {
                throw new InvalidOperationException(
                    "Unowned plaintext staging file: " +
                    entry.Name);
            }
        }

        foreach (var record in records.Where(x =>
            x.State == SqlBackupJournalState.Completed))
        {
            var matches = staging.Entries.Where(x =>
                x.Kind == SqlStagingEntryKind.CandidateBackup &&
                string.Equals(
                    x.Name,
                    record.BackupFileName,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (matches.Length != 1)
            {
                throw new InvalidOperationException(
                    "Completed SQL backup journal entry " +
                    "has no matching staging file.");
            }
        }
    }
}
