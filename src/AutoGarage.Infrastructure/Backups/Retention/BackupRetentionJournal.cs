
using System.Text.Json;

namespace AutoGarage.Infrastructure.Backups.Retention;

internal sealed record BackupRetentionJournalRecord(
    Guid OperationId,
    Guid BackupHistoryId,
    string PackageFileName,
    DateTime CreatedAtUtc,
    string State);

internal sealed class BackupRetentionJournal
{
    private const string PreparedExtension = ".prepared";
    private const string DeletingExtension = ".deleting";
    private const string CompletedExtension = ".completed";
    private const string RolledBackExtension = ".rolledback";
    private const string RollingBackExtension = ".rollingback";

    private readonly string _directory;

    internal BackupRetentionJournal(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException(
                "Retention journal directory must be absolute.",
                nameof(directory));
        }

        _directory = Path.GetFullPath(directory);
    }

    public IReadOnlyList<BackupRetentionJournalRecord> Inspect()
    {
        ValidateDirectory();

        var records = new List<BackupRetentionJournalRecord>();

        foreach (var path in Directory.EnumerateFileSystemEntries(
            _directory,
            "*",
            SearchOption.TopDirectoryOnly))
        {
            var attributes = File.GetAttributes(path);

            if ((attributes & FileAttributes.ReparsePoint) != 0 ||
                (attributes & FileAttributes.Directory) != 0)
            {
                throw new InvalidDataException(
                    "Unexpected retention journal entry.");
            }

            var filename = Path.GetFileName(path);

            var extension = Path.GetExtension(filename);

            var currentState = extension switch
            {
                PreparedExtension => "Prepared",
                DeletingExtension => "Deleting",
                CompletedExtension => "Completed",
                RolledBackExtension => "RolledBack",
                RollingBackExtension => "RollingBack",
                _ => throw new InvalidDataException(
                    "Unknown retention journal entry: " + filename)
            };

            if (!Guid.TryParseExact(
                    Path.GetFileNameWithoutExtension(filename),
                    "N",
                    out var operationId))
            {
                throw new InvalidDataException(
                    "Invalid retention journal operation ID.");
            }

            BackupRetentionJournalRecord? record;

            try
            {
                var bytes = File.ReadAllBytes(path);

                record = JsonSerializer.Deserialize<
                    BackupRetentionJournalRecord>(bytes);
            }
            catch (Exception ex) when (
                ex is JsonException ||
                ex is IOException)
            {
                throw new InvalidDataException(
                    "Retention journal cannot be read.",
                    ex);
            }

            if (record is null ||
                record.OperationId != operationId ||
                record.BackupHistoryId == Guid.Empty ||
                record.CreatedAtUtc == default ||
                record.State != "Prepared" ||
                record.PackageFileName !=
                    $"{record.BackupHistoryId:N}.agbackup")
            {
                throw new InvalidDataException(
                    "Invalid retention journal content.");
            }

            records.Add(record with { State = currentState });
        }

        if (records.Select(x => x.OperationId)
            .Distinct().Count() != records.Count ||
            records.Select(x => x.BackupHistoryId)
            .Distinct().Count() != records.Count)
        {
            throw new InvalidDataException(
                "Duplicate retention journal operations detected.");
        }

        return records;
    }

    public void MarkDeleting(Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));
        }

        var matches = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != "Prepared")
        {
            throw new InvalidOperationException(
                "Only a uniquely prepared retention operation " +
                "can transition to Deleting.");
        }

        File.Move(
            Path.Combine(
                _directory,
                $"{operationId:N}{PreparedExtension}"),
            Path.Combine(
                _directory,
                $"{operationId:N}{DeletingExtension}"),
            overwrite: false);
    }

    internal void MarkRolledBack(Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));
        }

        var matching = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matching.Length != 1 ||
            matching[0].State != "RollingBack")
        {
            throw new InvalidOperationException(
                "Only a uniquely deleting retention operation " +
                "can be marked as rolled back.");
        }

        File.Move(
            Path.Combine(
                _directory,
                $"{operationId:N}{RollingBackExtension}"),
            Path.Combine(
                _directory,
                $"{operationId:N}{RolledBackExtension}"),
            overwrite: false);
    }

    public void MarkCompleted(Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));
        }

        var matches = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != "Deleting")
        {
            throw new InvalidOperationException(
                "Only a uniquely deleting retention operation " +
                "can transition to Completed.");
        }

        File.Move(
            Path.Combine(
                _directory,
                $"{operationId:N}{DeletingExtension}"),
            Path.Combine(
                _directory,
                $"{operationId:N}{CompletedExtension}"),
            overwrite: false);
    }


    internal void MarkRollingBack(Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));
        }

        var matches = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != "Deleting")
        {
            throw new InvalidOperationException(
                "Only a uniquely Deleting retention operation " +
                "can transition to RollingBack.");
        }

        File.Move(
            Path.Combine(
                _directory,
                $"{operationId:N}{DeletingExtension}"),
            Path.Combine(
                _directory,
                $"{operationId:N}{RollingBackExtension}"),
            overwrite: false);
    }


    public BackupRetentionJournalRecord Prepare(Guid backupId) =>
        PrepareCore(backupId, false);

    // Caller holds the engine lock and has reconciled all previous completions.
    internal BackupRetentionJournalRecord PrepareScheduled(Guid backupId) =>
        PrepareCore(backupId, true);

    private BackupRetentionJournalRecord PrepareCore(Guid backupId, bool scheduled)
    {
        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        if (Inspect().Any(x => !scheduled || x.State != "Completed" || x.BackupHistoryId == backupId))
        {
            throw new InvalidOperationException(
                "An unresolved retention operation exists.");
        }

        var record = new BackupRetentionJournalRecord(
            Guid.NewGuid(),
            backupId,
            $"{backupId:N}.agbackup",
            DateTime.UtcNow,
            "Prepared");

        var path = Path.Combine(
            _directory,
            $"{record.OperationId:N}{PreparedExtension}");

        var bytes = JsonSerializer.SerializeToUtf8Bytes(record);

        using (var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            4096,
            FileOptions.WriteThrough))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }

        return record;
    }

    private void ValidateDirectory()
    {
        if (!Directory.Exists(_directory))
        {
            throw new DirectoryNotFoundException(
                "Retention journal directory is not provisioned.");
        }

        for (DirectoryInfo? current = new DirectoryInfo(_directory);
             current is not null;
             current = current.Parent)
        {
            var attributes = File.GetAttributes(current.FullName);

            if ((attributes & FileAttributes.ReparsePoint) != 0 ||
                (attributes & FileAttributes.Directory) == 0)
            {
                throw new InvalidDataException(
                    "Unsafe retention journal directory.");
            }
        }
    }
}
