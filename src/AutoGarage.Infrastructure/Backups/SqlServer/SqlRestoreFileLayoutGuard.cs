
using System.Data;
using Microsoft.Data.SqlClient;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal static class SqlRestoreFileLayoutGuard
{
    private sealed record DatabaseFile(
        string LogicalName,
        string PhysicalPath,
        string Type);

    internal static async Task ValidateAsync(
        SqlConnection connection,
        string backupPath,
        string databaseName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (connection.State != ConnectionState.Open ||
            !string.Equals(
                connection.Database,
                "master",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "File-layout validation requires an open " +
                "master database connection.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);

        var backupFiles = new List<DatabaseFile>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandTimeout = 120;

            command.CommandText = """
                RESTORE FILELISTONLY
                FROM DISK = @BackupPath
                WITH FILE = 1;
                """;

            command.Parameters.Add(
                "@BackupPath",
                SqlDbType.NVarChar,
                -1).Value = backupPath;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            var logicalOrdinal = reader.GetOrdinal("LogicalName");
            var physicalOrdinal = reader.GetOrdinal("PhysicalName");
            var typeOrdinal = reader.GetOrdinal("Type");
            var presentOrdinal = reader.GetOrdinal("IsPresent");

            while (await reader.ReadAsync(cancellationToken))
            {
                if (reader.IsDBNull(logicalOrdinal) ||
                    reader.IsDBNull(physicalOrdinal) ||
                    reader.IsDBNull(typeOrdinal) ||
                    reader.IsDBNull(presentOrdinal))
                {
                    throw new InvalidDataException(
                        "Incomplete SQL backup file metadata.");
                }

                if (!reader.GetBoolean(presentOrdinal))
                {
                    throw new InvalidDataException(
                        "Partial SQL database backups are not supported.");
                }

                var logical = reader.GetString(logicalOrdinal);
                var physical = reader.GetString(physicalOrdinal);
                var type = reader.GetString(typeOrdinal);

                if (string.IsNullOrWhiteSpace(logical) ||
                    string.IsNullOrWhiteSpace(physical) ||
                    type is not ("D" or "L"))
                {
                    throw new InvalidDataException(
                        "Unsupported SQL backup file layout.");
                }

                backupFiles.Add(new DatabaseFile(
                    logical,
                    NormalizePath(physical),
                    type));
            }
        }

        var currentFiles = new List<DatabaseFile>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandTimeout = 30;

            command.CommandText = """
                SELECT name, physical_name, type
                FROM sys.master_files
                WHERE database_id = DB_ID(@DatabaseName);
                """;

            command.Parameters.Add(
                "@DatabaseName",
                SqlDbType.NVarChar,
                128).Value = databaseName;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                if (reader.IsDBNull(0) ||
                    reader.IsDBNull(1) ||
                    reader.IsDBNull(2))
                {
                    throw new InvalidDataException(
                        "Incomplete target database file metadata.");
                }

                var typeCode = reader.GetByte(2);

                var type = typeCode switch
                {
                    0 => "D",
                    1 => "L",
                    _ => throw new InvalidOperationException(
                        "Unsupported target database file type.")
                };

                currentFiles.Add(new DatabaseFile(
                    reader.GetString(0),
                    NormalizePath(reader.GetString(1)),
                    type));
            }
        }

        if (backupFiles.Count < 2 ||
            currentFiles.Count < 2 ||
            backupFiles.Count != currentFiles.Count ||
            !backupFiles.Any(x => x.Type == "D") ||
            !backupFiles.Any(x => x.Type == "L"))
        {
            throw new InvalidOperationException(
                "SQL backup and target database file counts " +
                "or types are incompatible.");
        }

        if (backupFiles.Select(x => x.LogicalName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != backupFiles.Count ||
            currentFiles.Select(x => x.LogicalName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != currentFiles.Count)
        {
            throw new InvalidDataException(
                "Duplicate SQL logical file names detected.");
        }

        foreach (var backupFile in backupFiles)
        {
            var matches = currentFiles.Where(x =>
                string.Equals(
                    x.LogicalName,
                    backupFile.LogicalName,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (matches.Length != 1)
            {
                throw new InvalidOperationException(
                    "SQL logical file mismatch: " +
                    backupFile.LogicalName);
            }

            var currentFile = matches[0];

            if (backupFile.Type != currentFile.Type ||
                !string.Equals(
                    backupFile.PhysicalPath,
                    currentFile.PhysicalPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "SQL physical file layout mismatch for: " +
                    backupFile.LogicalName);
            }
        }
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) ||
            !Path.IsPathFullyQualified(path))
        {
            throw new InvalidDataException(
                "SQL database file path must be absolute.");
        }

        var fullPath = Path.GetFullPath(path);

        if (fullPath.Length < 3 ||
            !char.IsAsciiLetter(fullPath[0]) ||
            fullPath[1] != ':' ||
            fullPath[2] != '\\')
        {
            throw new InvalidDataException(
                "Only local SQL database file paths are supported.");
        }

        return Path.TrimEndingDirectorySeparator(fullPath);
    }
}
