using System.Data;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups.Options;
using Microsoft.Data.SqlClient;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

public sealed class SqlServerBackupService
    : ISqlServerBackupService
{
    private readonly SqlBackupConnectionFactory _connectionFactory;

    private readonly SqlBackupPathValidator _pathValidator;

    private readonly int _backupTimeout;

    private readonly int _verificationTimeout;

    private readonly SqlBackupFileCleanup _fileCleanup;

    private readonly SqlBackupOperationLock _operationLock;

    public SqlServerBackupService(
        SqlBackupConnectionFactory connectionFactory,
        SqlBackupPathValidator pathValidator,
        SqlServerBackupOptions options)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(pathValidator);
        ArgumentNullException.ThrowIfNull(options);

        options.Validate();

        _connectionFactory = connectionFactory;

        _pathValidator = pathValidator;

        _backupTimeout =
            options.BackupCommandTimeoutSeconds;

        _verificationTimeout =
            options.VerificationCommandTimeoutSeconds;

        _fileCleanup =
            new SqlBackupFileCleanup(pathValidator);

        _operationLock =
            new SqlBackupOperationLock();
    }
    public async Task CreateFullBackupAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await _operationLock.AcquireAsync(
                cancellationToken);

        var path =
            _pathValidator.ValidateForCreation(
                serverBackupPath);

        var ownsBackupFile = false;

        try
        {
            await using (var connection =
                await _connectionFactory.OpenAsync(
                    cancellationToken))
            {
                await ValidateTargetDatabaseAsync(
                    connection,
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                using (var reservation = new FileStream(
                    path,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None))
                {
                    ownsBackupFile = true;
                }

                cancellationToken.ThrowIfCancellationRequested();

                var databaseIdentifier = QuoteIdentifier(
                    _connectionFactory.DatabaseName);

                await using var command =
                    connection.CreateCommand();

                command.CommandTimeout =
                    _backupTimeout;

                command.CommandText = $"""
                BACKUP DATABASE {databaseIdentifier}
                TO DISK = @BackupPath
                WITH
                    COPY_ONLY,
                    INIT,
                    CHECKSUM,
                    STOP_ON_ERROR,
                    STATS = 10;
                """;

                AddPathParameter(command, path);

                await command.ExecuteNonQueryAsync(
                    cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();

            _pathValidator.ValidateExisting(path);
        }
        catch (Exception exception)
        {
            if (ownsBackupFile)
            {
                try
                {
                    await _fileCleanup.DeleteAsync(path);
                }
                catch (Exception cleanupException)
                {

                    exception.Data["BackupCleanupFailed"] = true;

                    exception.Data["BackupCleanupException"] =
                        cleanupException;

                    exception.Data["BackupCleanupPath"] = path;
                }
            }

            throw;
        }
    }

    public async Task VerifyAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await _operationLock.AcquireAsync(
                cancellationToken);

        var path =
            _pathValidator.ValidateExisting(
                serverBackupPath);

        await using var connection =
            await _connectionFactory.OpenAsync(
                cancellationToken);

        var metadata = await ReadMetadataCoreAsync(
            connection,
            path,
            cancellationToken);

        ValidateMetadata(metadata);

        await using var command =
            connection.CreateCommand();

        command.CommandTimeout =
            _verificationTimeout;

        command.CommandText = """
        RESTORE VERIFYONLY
        FROM DISK = @BackupPath
        WITH
            FILE = 1,
            CHECKSUM,
            STOP_ON_ERROR;
        """;

        AddPathParameter(command, path);

        await command.ExecuteNonQueryAsync(
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
    }

    public async Task<SqlBackupMetadata> ReadMetadataAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await _operationLock.AcquireAsync(
                cancellationToken);

        var path =
            _pathValidator.ValidateExisting(
                serverBackupPath);

        await using var connection =
            await _connectionFactory.OpenAsync(
                cancellationToken);

        var metadata = await ReadMetadataCoreAsync(
            connection,
            path,
            cancellationToken);

        ValidateMetadata(metadata);

        return metadata;
    }

    public Task RestoreAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new NotSupportedException(
            "Database restoration is disabled until " +
            "the restoration and maintenance workflow is implemented.");
    }

    private async Task ValidateTargetDatabaseAsync(
        SqlConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command =
            connection.CreateCommand();

        command.CommandTimeout = 30;

        command.CommandText = """
            SELECT
                database_id,
                state_desc,
                source_database_id
            FROM sys.databases
            WHERE name = @DatabaseName;
            """;

        command.Parameters.Add(
            "@DatabaseName",
            SqlDbType.NVarChar,
            128).Value = _connectionFactory.DatabaseName;

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The target database does not exist " +
                "or is not accessible.");
        }

        if (reader.GetInt32(0) <= 4)
        {
            throw new InvalidOperationException(
                "System database backups are not permitted.");
        }

        if (!string.Equals(
                reader.GetString(1),
                "ONLINE",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The target database is not online.");
        }

        if (!reader.IsDBNull(2))
        {
            throw new InvalidOperationException(
                "Database snapshots are not supported.");
        }
    }

    private async Task<SqlBackupMetadata> ReadMetadataCoreAsync(
        SqlConnection connection,
        string path,
        CancellationToken cancellationToken)
    {
        await using var command =
            connection.CreateCommand();

        command.CommandTimeout =
            _verificationTimeout;

        command.CommandText = """
            RESTORE HEADERONLY
            FROM DISK = @BackupPath;
            """;

        AddPathParameter(command, path);

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidDataException(
                "The SQL backup does not contain a valid header.");
        }

        var metadata = new SqlBackupMetadata
        {
            DatabaseName = ReadString(
                reader,
                "DatabaseName"),

            ServerName = ReadNullableString(
                reader,
                "ServerName"),

            BackupType = ReadInt32(
                reader,
                "BackupType"),

            Position = ReadInt32(
                reader,
                "Position"),

            BackupStartDate = ReadDateTime(
                reader,
                "BackupStartDate"),

            BackupFinishDate = ReadDateTime(
                reader,
                "BackupFinishDate"),

            BackupSizeBytes = Convert.ToDecimal(
                reader["BackupSize"]),

            HasBackupChecksums = ReadBoolean(
                reader,
                "HasBackupChecksums"),

            IsCopyOnly = ReadBoolean(
                reader,
                "IsCopyOnly"),

            IsDamaged = ReadBoolean(
                reader,
                "IsDamaged"),

            SoftwareVersionMajor = ReadInt32(
                reader,
                "SoftwareVersionMajor"),

            SoftwareVersionMinor = ReadInt32(
                reader,
                "SoftwareVersionMinor"),

            SoftwareVersionBuild = ReadInt32(
                reader,
                "SoftwareVersionBuild")
        };

        if (await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidDataException(
                "Multiple backup sets are not supported.");
        }

        return metadata;
    }

    private void ValidateMetadata(SqlBackupMetadata metadata)
    {
        if (!string.Equals(
                metadata.DatabaseName,
                _connectionFactory.DatabaseName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "The backup belongs to a different database.");
        }

        // SQL Server BackupType 1 = full database backup.

        if (metadata.BackupType != 1)
        {
            throw new InvalidDataException(
                "Only full database backups are supported.");
        }

        if (metadata.Position != 1)
        {
            throw new InvalidDataException(
                "Unexpected SQL backup set position.");
        }

        if (!metadata.HasBackupChecksums)
        {
            throw new InvalidDataException(
                "The SQL backup does not contain backup checksums.");
        }

        if (!metadata.IsCopyOnly)
        {
            throw new InvalidDataException(
                "The SQL backup is not a COPY_ONLY backup.");
        }

        if (metadata.IsDamaged)
        {
            throw new InvalidDataException(
                "The SQL backup is marked as damaged.");
        }

        if (metadata.BackupSizeBytes <= 0)
        {
            throw new InvalidDataException(
                "Invalid SQL backup size.");
        }
    }

    private static void AddPathParameter(
        SqlCommand command,
        string path)
    {
        command.Parameters.Add(
            "@BackupPath",
            SqlDbType.NVarChar,
            -1).Value = path;
    }

    private static string QuoteIdentifier(string identifier)
    {
        return "[" +
               identifier.Replace("]", "]]") +
               "]";
    }

    private static string ReadString(
        SqlDataReader reader,
        string column)
    {
        return reader.GetString(
            reader.GetOrdinal(column));
    }

    private static string? ReadNullableString(
        SqlDataReader reader,
        string column)
    {
        var ordinal = reader.GetOrdinal(column);

        return reader.IsDBNull(ordinal)
            ? null
            : reader.GetString(ordinal);
    }

    private static int ReadInt32(
        SqlDataReader reader,
        string column)
    {
        return Convert.ToInt32(reader[column]);
    }

    private static bool ReadBoolean(
        SqlDataReader reader,
        string column)
    {
        return Convert.ToBoolean(reader[column]);
    }

    private static DateTime ReadDateTime(
        SqlDataReader reader,
        string column)
    {
        return reader.GetDateTime(
            reader.GetOrdinal(column));
    }
}