
using System.Text.Json;
using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed record OfflineRestoreRecord
{
    public Guid OperationId { get; init; }
    public Guid BackupHistoryId { get; init; }
    public Guid? SelectedBackupSetGuid { get; init; }
    public Guid? RecoveryBackupId { get; init; }
    public string? RecoveryPackageSha256 { get; init; }
    public long? RecoveryPackageSizeBytes { get; init; }
    public string TargetDatabase { get; init; } = "";
    public string State { get; init; } = "";
    public string? FailureStage { get; init; }
    public DateTime? FailedAtUtc { get; init; }
    public string? LastCheckpoint { get; init; }
    public DateTime? CheckpointAtUtc { get; init; }
    public int? PreviousRestoreHistoryId { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
}

public sealed class OfflineRestoreJournal
{
    private readonly string _directory;
    private readonly string _archiveDirectory;
    private readonly object _sync = new();

    public OfflineRestoreJournal(BackupStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _directory = Path.GetFullPath(
            Path.Combine(
                options.CatalogDirectory,
                "Restore"));

        _archiveDirectory = Path.GetFullPath(
            Path.Combine(
                options.CatalogDirectory,
                "RestoreArchive"));
    }

    public bool IsRecoveryBackupReferenced(
    Guid backupHistoryId)
    {
        if (backupHistoryId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid backup identity is required.",
                nameof(backupHistoryId));
        }

        lock (_sync)
        {
            var active = Inspect();

            if (active is not null)
            {
                if (active.RecoveryBackupId == backupHistoryId)
                {
                    return true;
                }

                throw new InvalidOperationException(
                    "An active restore journal requires review.");
            }

            var catalogDirectory =
                Path.GetDirectoryName(_archiveDirectory)
                ?? throw new InvalidOperationException(
                    "Restore catalog directory is invalid.");

            RejectReparsePoint(catalogDirectory);

            var archiveEntry = Directory
                .EnumerateFileSystemEntries(
                    catalogDirectory,
                    "*",
                    SearchOption.TopDirectoryOnly)
                .SingleOrDefault(path =>
                    string.Equals(
                        Path.GetFileName(path),
                        "RestoreArchive",
                        StringComparison.OrdinalIgnoreCase));

            if (archiveEntry is null)
            {
                return false;
            }

            RejectReparsePoint(archiveEntry);

            if ((File.GetAttributes(archiveEntry) &
                 FileAttributes.Directory) == 0)
            {
                throw new InvalidDataException(
                    "Restore archive path is invalid.");
            }

            foreach (var path in Directory.EnumerateFileSystemEntries(
                         archiveEntry,
                         "*",
                         SearchOption.TopDirectoryOnly))
            {
                RejectReparsePoint(path);

                var attributes = File.GetAttributes(path);

                if ((attributes & FileAttributes.Directory) != 0 ||
                    !string.Equals(
                        Path.GetExtension(path),
                        ".json",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        "Unexpected restore archive entry.");
                }

                var info = new FileInfo(path);

                if (info.Length <= 0 ||
                    info.Length > 1024 * 1024)
                {
                    throw new InvalidDataException(
                        "Invalid restore archive record size.");
                }

                var record =
                    JsonSerializer.Deserialize<OfflineRestoreRecord>(
                        File.ReadAllText(path));

                if (record is null ||
                    record.OperationId == Guid.Empty ||
                    record.BackupHistoryId == Guid.Empty ||
                    record.State != "Completed" ||
                    string.IsNullOrWhiteSpace(
                        record.TargetDatabase) ||
                    record.RecoveryBackupId is null ||
                    record.RecoveryBackupId == Guid.Empty ||
                    record.RecoveryBackupId ==
                        record.BackupHistoryId ||
                    record.RecoveryPackageSizeBytes is null or <= 0 ||
                    string.IsNullOrWhiteSpace(
                        record.RecoveryPackageSha256) ||
                    record.RecoveryPackageSha256.Length != 64 ||
                    !record.RecoveryPackageSha256.All(
                        Uri.IsHexDigit) ||
                    record.CreatedAtUtc == default ||
                    record.UpdatedAtUtc < record.CreatedAtUtc ||
                    !string.Equals(
                        Path.GetFileName(path),
                        $"{record.OperationId:N}.json",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        "Invalid completed restore archive record.");
                }

                if (record.RecoveryBackupId == backupHistoryId)
                {
                    return true;
                }
            }

            return false;
        }
    }


    public void ArchiveCompleted(
    Guid operationId,
    string expectedDatabase)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid restore operation ID is required.",
                nameof(operationId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedDatabase);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Restore journal archival requires Windows.");
        }

        lock (_sync)
        {
            var current = Inspect()
                ?? throw new InvalidOperationException(
                    "No restore journal exists for archival.");

            if (current.OperationId != operationId)
            {
                throw new InvalidOperationException(
                    "Restore operation identity mismatch.");
            }

            if (current.State != "Completed")
            {
                throw new InvalidOperationException(
                    "Only completed restore operations " +
                    "can be archived.");
            }

            if (!string.Equals(
                    current.TargetDatabase,
                    expectedDatabase,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Restore journal target database mismatch.");
            }

            if (current.RecoveryBackupId is null ||
                current.RecoveryBackupId == Guid.Empty ||
                current.RecoveryBackupId == current.BackupHistoryId ||
                string.IsNullOrWhiteSpace(
                    current.RecoveryPackageSha256) ||
                current.RecoveryPackageSha256.Length != 64 ||
                !current.RecoveryPackageSha256.All(Uri.IsHexDigit) ||
                current.RecoveryPackageSizeBytes is null or <= 0)
            {
                throw new InvalidDataException(
                    "Completed restore recovery evidence is invalid.");
            }

            if (current.CreatedAtUtc == default ||
                current.UpdatedAtUtc == default ||
                current.UpdatedAtUtc < current.CreatedAtUtc)
            {
                throw new InvalidDataException(
                    "Restore journal timestamps are invalid.");
            }

            EnsureArchiveDirectory();

            var sourcePath = GetPath(operationId);

            var archivePath = Path.Combine(
                _archiveDirectory,
                $"{operationId:N}.json");

            RejectReparsePoint(sourcePath);

            if (File.Exists(archivePath) ||
                Directory.Exists(archivePath))
            {
                throw new InvalidOperationException(
                    "An archive already exists for this " +
                    "restore operation.");
            }

            File.Move(
                sourcePath,
                archivePath,
                overwrite: false);
        }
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

    public void MarkExecuting(
        Guid operationId,
        Guid selectedBackupSetGuid)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Restore operation ID is required.",
                nameof(operationId));
        }

        if (selectedBackupSetGuid == Guid.Empty)
        {
            throw new ArgumentException(
                "Verified SQL backup set identity is required.",
                nameof(selectedBackupSetGuid));
        }

        lock (_sync)
        {
            var record = Inspect()
                ?? throw new InvalidOperationException(
                    "Restore journal is missing.");

            if (record.OperationId != operationId ||
                record.State != "Preparing" ||
                record.SelectedBackupSetGuid.HasValue ||
                record.RecoveryBackupId is null ||
                record.RecoveryBackupId == Guid.Empty ||
                record.RecoveryBackupId == record.BackupHistoryId ||
                string.IsNullOrWhiteSpace(
                    record.RecoveryPackageSha256) ||
                record.RecoveryPackageSha256.Length != 64 ||
                !record.RecoveryPackageSha256.All(Uri.IsHexDigit) ||
                record.RecoveryPackageSizeBytes is null or <= 0)
            {
                throw new InvalidOperationException(
                    "Verified recovery backup evidence and " +
                    "a new SQL backup set identity are required " +
                    "before database restoration.");
            }

            Transition(
                operationId,
                "Preparing",
                "Executing",
                selectedBackupSetGuid: selectedBackupSetGuid);
        }
    }

    public void RecordExecutionCheckpoint(
    Guid operationId,
    string checkpoint,
    int previousRestoreHistoryId)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Restore operation ID is required.",
                nameof(operationId));
        }

        if (previousRestoreHistoryId < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(previousRestoreHistoryId));
        }

        if (checkpoint is not (
            "RestoreCommandPending" or
            "RestoreCommandReturned" or
            "DatabaseVerified" or
            "StagingCleaned"))
        {
            throw new ArgumentException(
                "Unknown restore execution checkpoint.",
                nameof(checkpoint));
        }

        lock (_sync)
        {
            var current = Inspect()
                ?? throw new InvalidOperationException(
                    "Restore journal is missing.");

            if (current.OperationId != operationId ||
                current.State != "Executing" ||
                current.SelectedBackupSetGuid is null ||
                current.SelectedBackupSetGuid == Guid.Empty)
            {
                throw new InvalidOperationException(
                    "Restore checkpoint operation mismatch.");
            }

            if (current.PreviousRestoreHistoryId.HasValue &&
                current.PreviousRestoreHistoryId.Value !=
                    previousRestoreHistoryId)
            {
                throw new InvalidOperationException(
                    "Restore history baseline changed.");
            }

            var validTransition =
                (current.LastCheckpoint, checkpoint) switch
                {
                    (null, "RestoreCommandPending") => true,

                    ("RestoreCommandPending",
                        "RestoreCommandReturned") => true,

                    ("RestoreCommandReturned",
                        "DatabaseVerified") => true,

                    ("DatabaseVerified",
                        "StagingCleaned") => true,

                    _ => false
                };

            if (!validTransition)
            {
                throw new InvalidOperationException(
                    "Invalid restore checkpoint transition.");
            }

            var now = DateTime.UtcNow;

            var updated = current with
            {
                LastCheckpoint = checkpoint,
                CheckpointAtUtc = now,
                PreviousRestoreHistoryId =
                    previousRestoreHistoryId,
                UpdatedAtUtc = now
            };

            var path = GetPath(operationId);

            var temporary =
                path + "." +
                Guid.NewGuid().ToString("N") +
                ".tmp";

            WriteFile(temporary, updated);

            File.Move(
                temporary,
                path,
                overwrite: true);
        }
    }

    internal void RecordCatalogReconciled(
    OfflineRestoreRecord expectedRecord)
    {
        ArgumentNullException.ThrowIfNull(expectedRecord);

        lock (_sync)
        {
            var current = Inspect()
                ?? throw new InvalidOperationException(
                    "Restore journal is missing.");

            if (current != expectedRecord ||
                current.OperationId == Guid.Empty ||
                current.BackupHistoryId == Guid.Empty ||
                current.State != "Executing" ||
                current.LastCheckpoint != "StagingCleaned" ||
                current.CheckpointAtUtc is null ||
                current.PreviousRestoreHistoryId is null or < 0 ||
                current.SelectedBackupSetGuid is null ||
                current.SelectedBackupSetGuid == Guid.Empty ||
                current.RecoveryBackupId is null ||
                current.RecoveryBackupId == Guid.Empty ||
                current.RecoveryBackupId ==
                    current.BackupHistoryId ||
                current.RecoveryPackageSizeBytes is null or <= 0 ||
                string.IsNullOrWhiteSpace(
                    current.RecoveryPackageSha256) ||
                current.RecoveryPackageSha256.Length != 64 ||
                !current.RecoveryPackageSha256.All(Uri.IsHexDigit) ||
                current.FailureStage is not null ||
                current.FailedAtUtc.HasValue)
            {
                throw new InvalidOperationException(
                    "Invalid catalog reconciliation checkpoint.");
            }

            var now = DateTime.UtcNow;

            if (now < current.CheckpointAtUtc.Value)
            {
                throw new InvalidOperationException(
                    "Catalog reconciliation timestamp is invalid.");
            }

            var updated = current with
            {
                LastCheckpoint = "CatalogReconciled",
                CheckpointAtUtc = now,
                UpdatedAtUtc = now
            };

            var path = GetPath(current.OperationId);

            var temporary =
                path + "." +
                Guid.NewGuid().ToString("N") +
                ".tmp";

            WriteFile(temporary, updated);

            File.Move(
                temporary,
                path,
                overwrite: true);

            if (Inspect() != updated)
            {
                throw new InvalidDataException(
                    "Catalog reconciliation checkpoint " +
                    "could not be verified.");
            }
        }
    }

    public void MarkCompleted(Guid operationId)
    {
        lock (_sync)
        {
            var current = Inspect()
                ?? throw new InvalidOperationException(
                    "Restore journal is missing.");

            if (current.OperationId != operationId ||
                current.State != "Executing" ||
                current.SelectedBackupSetGuid is null ||
                current.SelectedBackupSetGuid == Guid.Empty ||
                current.LastCheckpoint != "CatalogReconciled" ||
                current.CheckpointAtUtc is null ||
                current.PreviousRestoreHistoryId is null or < 0 ||
                current.FailureStage is not null ||
                current.FailedAtUtc.HasValue ||
                current.RecoveryBackupId is null ||
                current.RecoveryBackupId == Guid.Empty ||
                current.RecoveryBackupId == current.BackupHistoryId ||
                current.RecoveryPackageSizeBytes is null or <= 0 ||
                string.IsNullOrWhiteSpace(current.RecoveryPackageSha256) ||
                current.RecoveryPackageSha256.Length != 64 ||
                !current.RecoveryPackageSha256.All(Uri.IsHexDigit))
            {
                throw new InvalidOperationException(
                    "Restore completion requires verified database " +
                    "restoration, staging cleanup and catalog reconciliation.");
            }

            Transition(
                operationId,
                "Executing",
                "Completed");
        }
    }

    public void MarkRequiresReview(
        Guid operationId,
        string expectedState,
        string? failureStage = null)
    {
        if (expectedState is not ("Preparing" or "Executing"))
        {
            throw new InvalidOperationException(
                "Only preparing or executing restore " +
                "operations can require recovery review.");
        }

        if (failureStage is not null &&
            (string.IsNullOrWhiteSpace(failureStage) ||
             failureStage.Length > 100))
        {
            throw new ArgumentException(
                "Invalid restore failure stage.",
                nameof(failureStage));
        }

        Transition(
            operationId,
            expectedState,
            "RequiresReview",
            failureStage);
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
        string newState,
        string? failureStage = null,
        Guid? selectedBackupSetGuid = null)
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

            if (newState == "Executing")
            {
                if (expectedState != "Preparing" ||
                    selectedBackupSetGuid is null ||
                    selectedBackupSetGuid == Guid.Empty ||
                    current.SelectedBackupSetGuid.HasValue)
                {
                    throw new InvalidOperationException(
                        "Invalid SQL backup identity transition.");
                }
            }
            else if (selectedBackupSetGuid.HasValue)
            {
                throw new InvalidOperationException(
                    "SQL backup identity cannot be replaced.");
            }

            var now = DateTime.UtcNow;

            var updated = current with
            {
                State = newState,

                SelectedBackupSetGuid =
                    selectedBackupSetGuid ??
                    current.SelectedBackupSetGuid,

                FailureStage = newState == "RequiresReview"
                    ? failureStage
                    : null,

                FailedAtUtc = newState == "RequiresReview"
                    ? now
                    : null,

                UpdatedAtUtc = now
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

    private void EnsureArchiveDirectory()
    {
        var current = new DirectoryInfo(
            _archiveDirectory);

        while (current is not null)
        {
            if (current.Exists &&
                (current.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Restore archive cannot use symbolic " +
                    "links or reparse points.");
            }

            current = current.Parent;
        }

        Directory.CreateDirectory(_archiveDirectory);

        RejectReparsePoint(_archiveDirectory);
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