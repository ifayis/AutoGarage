
using System.Text;
using System.Text.Json;

namespace AutoGarage.Infrastructure.Backups.SqlServer;


internal enum SqlBackupJournalState
{
    Pending,
    Completed,
    Recovering,
    Resolved,
    Finalizing,
    Finalized
}

internal sealed record SqlBackupJournalRecord(
    Guid OperationId,
    string DatabaseName,
    string BackupFileName,
    DateTimeOffset CreatedAtUtc,
    SqlBackupJournalState State);

internal sealed class SqlBackupRecoveryJournal
{
    private readonly string _directory;

    internal SqlBackupRecoveryJournal(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        if (!Path.IsPathFullyQualified(directory))
            throw new ArgumentException(
                "Journal directory must be absolute.",
                nameof(directory));

        _directory = Path.GetFullPath(directory);
    }

    public IReadOnlyList<SqlBackupJournalRecord> Inspect()
    {
        ValidateDirectory();

        var result = new List<SqlBackupJournalRecord>();

        foreach (var path in Directory.EnumerateFileSystemEntries(
                     _directory, "*",
                     SearchOption.TopDirectoryOnly))
        {
            var attributes = File.GetAttributes(path);

            if ((attributes & FileAttributes.ReparsePoint) != 0 ||
                (attributes & FileAttributes.Directory) != 0)
            {
                throw new InvalidDataException(
                    "Unexpected journal directory entry: " +
                    Path.GetFileName(path));
            }

            var fileName = Path.GetFileName(path);
            var extension = Path.GetExtension(fileName);

            SqlBackupJournalState state;

            state = extension switch
            {
                ".pending" => SqlBackupJournalState.Pending,
                ".completed" => SqlBackupJournalState.Completed,
                ".recovering" => SqlBackupJournalState.Recovering,
                ".resolved" => SqlBackupJournalState.Resolved,
                ".finalizing" => SqlBackupJournalState.Finalizing,
                ".finalized" => SqlBackupJournalState.Finalized,
                _ => throw new InvalidDataException(
                    "Unexpected journal file: " + fileName)
            };

            var stem = Path.GetFileNameWithoutExtension(
                fileName);

            if (!Guid.TryParseExact(stem, "N",
                    out var operationId))
            {
                throw new InvalidDataException(
                    "Invalid recovery journal filename.");
            }

            SqlBackupJournalPayload? payload;


            try
            {
                var bytes = File.ReadAllBytes(path);

                payload = JsonSerializer.Deserialize<
                    SqlBackupJournalPayload>(bytes);
            }
            catch (Exception ex)
                when (ex is JsonException ||
                      ex is IOException)
            {
                throw new InvalidDataException(
                    "Recovery journal could not be read: " +
                    fileName, ex);
            }

            if (payload is null ||
                payload.OperationId != operationId ||
                string.IsNullOrWhiteSpace(payload.DatabaseName) ||
                !IsGuidBackupName(payload.BackupFileName) ||
                payload.CreatedAtUtc == default)
            {
                throw new InvalidDataException(
                    "Invalid recovery journal content: " +
                    fileName);
            }

            if (payload.ExecutionIdentity is not null)
            {
                ValidateIdentity(payload.ExecutionIdentity);
            }

            result.Add(new SqlBackupJournalRecord(
                operationId,
                payload.DatabaseName,
                payload.BackupFileName,
                payload.CreatedAtUtc,
                state));
        }

        return result;
    }


    public void RequireNoUnresolvedOperations()
    {
        var records = Inspect();

        if (records.Any(x =>
                x.State == SqlBackupJournalState.Pending ||
                x.State == SqlBackupJournalState.Recovering ||
                x.State == SqlBackupJournalState.Finalizing))
        {
            throw new InvalidOperationException(
                "Unresolved SQL backup recovery state detected.");
        }
    }

    public Guid Begin(
        string databaseName,
        string backupFileName)
    {
        if (string.IsNullOrWhiteSpace(databaseName) ||
            databaseName.Length > 128)
            throw new ArgumentException(
                "Invalid database name.",
                nameof(databaseName));

        if (!IsGuidBackupName(backupFileName))
            throw new ArgumentException(
                "Invalid backup filename.",
                nameof(backupFileName));

        RequireNoUnresolvedOperations();

        var id = Guid.NewGuid();

        var payload = new SqlBackupJournalPayload
        {
            OperationId = id,
            DatabaseName = databaseName,
            BackupFileName = backupFileName,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        var path = GetPath(id, ".pending");

        var bytes = Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(payload));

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

        return id;
    }

    public void MarkCompleted(Guid operationId)
    {
        if (operationId == Guid.Empty)
            throw new ArgumentException(
                "Operation ID must not be empty.",
                nameof(operationId));

        ValidateDirectory();

        var source = GetPath(operationId, ".pending");
        var destination = GetPath(operationId, ".completed");

        var record = Inspect().SingleOrDefault(x =>
            x.OperationId == operationId &&
            x.State == SqlBackupJournalState.Pending);

        if (record is null)
            throw new InvalidOperationException(
                "Pending backup operation was not found.");

        File.Move(source, destination, overwrite: false);
    }

    private void ValidateDirectory()
    {
        if (!Directory.Exists(_directory))
            throw new DirectoryNotFoundException(
                "Recovery journal directory is missing: " +
                _directory);

        var attributes = File.GetAttributes(_directory);

        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException(
                "Recovery journal directory is a reparse point.");
    }

    private string GetPath(Guid id, string extension) =>
        Path.Combine(
            _directory,
            id.ToString("N") + extension);

    private static bool IsGuidBackupName(string? name)
    {
        if (string.IsNullOrEmpty(name) ||
            !name.EndsWith(".bak", StringComparison.Ordinal))
            return false;

        var stem = name[..^4];

        return Guid.TryParseExact(stem, "N", out _);
    }

    internal sealed record SqlBackupRecoveryIdentity(
        int SessionId,
        Guid ConnectionId,
        DateTime SessionLoginTime,
        string ServerName,
        DateTime ServerStartTime)
    {
        public static SqlBackupRecoveryIdentity FromSql(
            SqlBackupExecutionIdentity identity)
        {
            ArgumentNullException.ThrowIfNull(identity);

            return new SqlBackupRecoveryIdentity(
                identity.SessionId,
                identity.ConnectionId,
                identity.SessionLoginTime,
                identity.ServerName,
                identity.ServerStartTime);
        }

        public SqlBackupExecutionIdentity ToSqlIdentity()
        {
            return new SqlBackupExecutionIdentity(
                SessionId,
                ConnectionId,
                SessionLoginTime,
                ServerName,
                ServerStartTime);
        }
    }


    private sealed class SqlBackupJournalPayload
    {
        public Guid OperationId { get; set; }
        public string DatabaseName { get; set; } = "";
        public string BackupFileName { get; set; } = "";
        public DateTimeOffset CreatedAtUtc { get; set; }
        public SqlBackupRecoveryIdentity? ExecutionIdentity { get; set; }
    }


    public void AttachExecutionIdentity(
        Guid operationId,
        SqlBackupExecutionIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);

        ValidateDirectory();

        if (operationId == Guid.Empty)
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));

        var persisted =
            SqlBackupRecoveryIdentity.FromSql(identity);

        ValidateIdentity(persisted);

        var pendingPath =
            GetPath(operationId, ".pending");

        if (!File.Exists(pendingPath))
            throw new InvalidOperationException(
                "Pending recovery record does not exist.");

        var records = Inspect();

        var matching = records
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matching.Length != 1 ||
            matching[0].State != SqlBackupJournalState.Pending)
        {
            throw new InvalidOperationException(
                "Operation is not uniquely pending.");
        }

        var payload = JsonSerializer.Deserialize<
            SqlBackupJournalPayload>(
                File.ReadAllBytes(pendingPath));

        if (payload is null ||
            payload.OperationId != operationId ||
            string.IsNullOrWhiteSpace(payload.DatabaseName) ||
            payload.CreatedAtUtc == default ||
            !IsGuidBackupName(payload.BackupFileName))
        {
            throw new InvalidDataException(
                "Pending journal payload is invalid.");
        }

        if (payload.ExecutionIdentity is not null)
        {
            throw new InvalidOperationException(
                "Execution identity has already been recorded.");
        }

        payload.ExecutionIdentity = persisted;

        var temporaryPath = Path.Combine(
            _directory,
            operationId.ToString("N") + "." +
            Guid.NewGuid().ToString("N") + ".writing");

        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(
                payload);

            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            File.Replace(
                temporaryPath,
                pendingPath,
                destinationBackupFileName: null);
        }
        finally
        {
        }
    }

    public SqlBackupRecoveryIdentity?
        ReadExecutionIdentity(Guid operationId)
    {
        ValidateDirectory();

        if (operationId == Guid.Empty)
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));

        var records = Inspect();

        var matches = records
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matches.Length != 1)
            throw new InvalidOperationException(
                "Operation record is missing or ambiguous.");


        var extension = matches[0].State switch
        {
            SqlBackupJournalState.Pending => ".pending",
            SqlBackupJournalState.Completed => ".completed",
            SqlBackupJournalState.Recovering => ".recovering",
            SqlBackupJournalState.Resolved => ".resolved",
            SqlBackupJournalState.Finalizing => ".finalizing",
            SqlBackupJournalState.Finalized => ".finalized",
            _ => throw new InvalidDataException(
                "Unknown recovery journal state.")
        };

        var path = GetPath(operationId, extension);

        var payload = JsonSerializer.Deserialize<
            SqlBackupJournalPayload>(
                File.ReadAllBytes(path));

        if (payload is null ||
            payload.OperationId != operationId)
        {
            throw new InvalidDataException(
                "Recovery record identity mismatch.");
        }

        if (payload.ExecutionIdentity is not null)
            ValidateIdentity(payload.ExecutionIdentity);

        return payload.ExecutionIdentity;
    }


    public void MarkFinalized(Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));
        }

        ValidateDirectory();

        var matching = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matching.Length != 1 ||
            matching[0].State != SqlBackupJournalState.Finalizing)
        {
            throw new InvalidOperationException(
                "Only a uniquely finalizing backup " +
                "can be marked as finalized.");
        }

        File.Move(
            GetPath(operationId, ".finalizing"),
            GetPath(operationId, ".finalized"),
            overwrite: false);
    }



    public void MarkFinalizing(Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));
        }

        ValidateDirectory();

        var matching = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matching.Length != 1 ||
            matching[0].State != SqlBackupJournalState.Completed)
        {
            throw new InvalidOperationException(
                "Only a uniquely completed SQL backup " +
                "can enter finalization.");
        }

        File.Move(
            GetPath(operationId, ".completed"),
            GetPath(operationId, ".finalizing"),
            overwrite: false);
    }
    public void MarkRecovering(Guid operationId)
    {
        if (operationId == Guid.Empty)
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));

        var matches = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != SqlBackupJournalState.Pending)
        {
            throw new InvalidOperationException(
                "Operation is not uniquely pending.");
        }

        File.Move(
            GetPath(operationId, ".pending"),
            GetPath(operationId, ".recovering"),
            overwrite: false);
    }
    public void MarkFailedCompletedAsRecovering(Guid operationId)
    {
        if (operationId == Guid.Empty)
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));

        ValidateDirectory();

        var matches = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != SqlBackupJournalState.Completed)
        {
            throw new InvalidOperationException(
                "A unique completed backup journal is required.");
        }

        File.Move(
            GetPath(operationId, ".completed"),
            GetPath(operationId, ".recovering"),
            overwrite: false);
    }

    public void MarkResolved(Guid operationId)
    {
        if (operationId == Guid.Empty)
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));

        var matches = Inspect()
            .Where(x => x.OperationId == operationId)
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != SqlBackupJournalState.Recovering)
        {
            throw new InvalidOperationException(
                "Operation is not uniquely recovering.");
        }

        File.Move(
            GetPath(operationId, ".recovering"),
            GetPath(operationId, ".resolved"),
            overwrite: false);
    }


    private static void ValidateIdentity(
        SqlBackupRecoveryIdentity identity)
    {
        if (identity.SessionId <= 0 ||
            identity.ConnectionId == Guid.Empty ||
            identity.SessionLoginTime == default ||
            identity.ServerStartTime == default ||
            string.IsNullOrWhiteSpace(identity.ServerName) ||
            identity.ServerName.Length > 128)
        {
            throw new InvalidDataException(
                "Invalid persisted SQL execution identity.");
        }
    }

}
