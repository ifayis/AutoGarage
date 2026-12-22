
using System.Text.Json;
using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed record OfflineRestoreRecord
{
    public Guid OperationId { get; init; }
    public Guid BackupHistoryId { get; init; }
    public Guid? RecoveryBackupId { get; init; }
    public string? RecoveryPackageSha256 { get; init; }
    public long? RecoveryPackageSizeBytes { get; init; }
    public string TargetDatabase { get; init; } = "";
    public string State { get; init; } = "";
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
}

public sealed class OfflineRestoreJournal
{
    private readonly string _directory;
    private readonly object _sync = new();

    public OfflineRestoreJournal(BackupStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _directory = Path.GetFullPath(
            Path.Combine(options.CatalogDirectory, "Restore"));
    }

    public OfflineRestoreRecord Begin(
        Guid backupHistoryId,
        string targetDatabase)
    {
        if (backupHistoryId == Guid.Empty)
            throw new ArgumentException(
                "Backup ID is required.", nameof(backupHistoryId));

        if (string.IsNullOrWhiteSpace(targetDatabase))
            throw new ArgumentException(
                "Target database is required.",
                nameof(targetDatabase));

        lock (_sync)
        {
            EnsureDirectory();

            if (Directory.EnumerateFileSystemEntries(
                    _directory).Any())
            {
                throw new InvalidOperationException(
                    "Previous restore records exist. " +
                    "Manual recovery review is required.");
            }

            var now = DateTime.UtcNow;

            var record = new OfflineRestoreRecord
            {
                OperationId = Guid.NewGuid(),
                BackupHistoryId = backupHistoryId,
                TargetDatabase = targetDatabase,
                State = "Preparing",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            WriteNew(record);
            return record;
        }
    }

    public void MarkExecuting(Guid operationId)
    {
        lock (_sync)
        {
            var record = Inspect()
                ?? throw new InvalidOperationException(
                    "Restore journal is missing.");

            if (record.OperationId != operationId ||
                record.State != "Preparing" ||
                record.RecoveryBackupId is null ||
                record.RecoveryBackupId == Guid.Empty ||
                string.IsNullOrWhiteSpace(
                    record.RecoveryPackageSha256) ||
                record.RecoveryPackageSha256.Length != 64 ||
                record.RecoveryPackageSizeBytes is null or <= 0)
            {
                throw new InvalidOperationException(
                    "Verified recovery backup evidence is required " +
                    "before database restoration.");
            }

            Transition(operationId, "Preparing", "Executing");
        }
    }

    public void MarkCompleted(Guid operationId) =>
        Transition(operationId, "Executing", "Completed");

    public void MarkRequiresReview(
        Guid operationId,
        string expectedState)
    {
        Transition(
            operationId,
            expectedState,
            "RequiresReview");
    }

    public OfflineRestoreRecord? Inspect()
    {
        lock (_sync)
        {
            EnsureDirectory();

            var files = Directory.GetFiles(
                _directory, "*.json");

            if (files.Length == 0)
            {
                if (Directory.EnumerateFileSystemEntries(
                        _directory).Any())
                {
                    throw new InvalidDataException(
                        "Unexpected restore journal files.");
                }

                return null;
            }

            if (files.Length != 1 ||
                Directory.EnumerateFileSystemEntries(
                    _directory).Count() != 1)
            {
                throw new InvalidDataException(
                    "Restore journal contains unexpected files.");
            }

            RejectReparsePoint(files[0]);

            var record =
                JsonSerializer.Deserialize<OfflineRestoreRecord>(
                    File.ReadAllText(files[0]));

            if (record is null ||
                record.OperationId == Guid.Empty ||
                record.BackupHistoryId == Guid.Empty ||
                string.IsNullOrWhiteSpace(record.TargetDatabase) ||
                record.State is not (
                    "Preparing" or "Executing" or
                    "Completed" or "RequiresReview") ||
                Path.GetFileName(files[0]) !=
                    $"{record.OperationId:N}.json")
            {
                throw new InvalidDataException(
                    "Restore journal is invalid.");
            }

            return record;
        }
    }

    private void Transition(
        Guid operationId,
        string expectedState,
        string newState)
    {
        lock (_sync)
        {
            var current = Inspect()
                ?? throw new InvalidOperationException(
                    "Restore journal is missing.");

            if (current.OperationId != operationId ||
                current.State != expectedState)
            {
                throw new InvalidOperationException(
                    "Restore journal state mismatch.");
            }

            var updated = current with
            {
                State = newState,
                UpdatedAtUtc = DateTime.UtcNow
            };

            var path = GetPath(operationId);
            var temporary = path + "." +
                Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                WriteFile(temporary, updated);
                File.Move(temporary, path, overwrite: true);
            }
            finally
            {
            }
        }
    }

    private void WriteNew(OfflineRestoreRecord record)
    {
        WriteFile(GetPath(record.OperationId), record);
    }

    private static void WriteFile(
        string path,
        OfflineRestoreRecord record)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(record);

        using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None);

        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    private string GetPath(Guid id) =>
        Path.Combine(_directory, $"{id:N}.json");

    private void EnsureDirectory()
    {
        var current = new DirectoryInfo(_directory);

        while (current is not null)
        {
            if (current.Exists &&
                (current.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Restore journal cannot use reparse points.");
            }

            current = current.Parent;
        }

        Directory.CreateDirectory(_directory);
    }

    private static void RejectReparsePoint(string path)
    {
        if ((File.GetAttributes(path) &
             FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                "Restore journal cannot use symbolic links.");
        }
    }

    public void RecordRecoveryBackup(
        Guid operationId,
        Guid recoveryBackupId,
        string sha256,
        long fileSizeBytes)
    {
        if (operationId == Guid.Empty ||
            recoveryBackupId == Guid.Empty ||
            sha256 is null ||
            sha256.Length != 64 ||
            !sha256.All(Uri.IsHexDigit) ||
            fileSizeBytes <= 0)
        {
            throw new ArgumentException(
                "Invalid recovery backup evidence.");
        }

        lock (_sync)
        {
            var current = Inspect()
                ?? throw new InvalidOperationException(
                    "Restore journal is missing.");

            if (current.OperationId != operationId ||
                current.State != "Preparing" ||
                current.RecoveryBackupId is not null)
            {
                throw new InvalidOperationException(
                    "Recovery backup evidence cannot be recorded " +
                    "in the current restore state.");
            }

            var updated = current with
            {
                RecoveryBackupId = recoveryBackupId,
                RecoveryPackageSha256 = sha256.ToUpperInvariant(),
                RecoveryPackageSizeBytes = fileSizeBytes,
                UpdatedAtUtc = DateTime.UtcNow
            };

            var path = GetPath(operationId);
            var temporary = path + "." +
                Guid.NewGuid().ToString("N") + ".tmp";

            WriteFile(temporary, updated);
            File.Move(temporary, path, overwrite: true);
        }
    }
}