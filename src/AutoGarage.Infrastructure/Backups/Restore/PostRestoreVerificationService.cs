using AutoGarage.Infrastructure.Backups.SqlServer;
using System.Data;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed class PostRestoreVerificationService
{
    private readonly SqlBackupConnectionFactory _connectionFactory;

    public PostRestoreVerificationService(
        SqlBackupConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory
            ?? throw new ArgumentNullException(
                nameof(connectionFactory));
    }

    public async Task<int> CaptureRestoreHistoryIdAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var connection =
            await _connectionFactory.OpenAsync(
                cancellationToken);

        await _connectionFactory.VerifyServerIdentityAsync(
            connection,
            cancellationToken);

        if (!string.Equals(
                connection.Database,
                "master",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Restore history verification requires " +
                "a master database connection.");
        }

        await using var command = connection.CreateCommand();

        command.CommandTimeout = 30;

        command.CommandText = """
            SELECT ISNULL(MAX(restore_history_id), 0)
            FROM msdb.dbo.restorehistory
            WHERE destination_database_name = @DatabaseName;
            """;

        command.Parameters.Add(
            "@DatabaseName",
            SqlDbType.NVarChar,
            128).Value = _connectionFactory.DatabaseName;

        var result = await command.ExecuteScalarAsync(
            cancellationToken);

        if (result is null || result == DBNull.Value)
        {
            throw new InvalidOperationException(
                "Unable to establish restore history baseline.");
        }

        return Convert.ToInt32(result);
    }

    public async Task VerifyAsync(
        int previousRestoreHistoryId,
        Guid expectedBackupSetGuid,
        CancellationToken cancellationToken = default)
    {
        if (previousRestoreHistoryId < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(previousRestoreHistoryId));
        }

        if (expectedBackupSetGuid == Guid.Empty)
        {
            throw new ArgumentException(
                "Expected SQL backup set identity is required.",
                nameof(expectedBackupSetGuid));
        }

        cancellationToken.ThrowIfCancellationRequested();

        await using var connection =
            await _connectionFactory.OpenAsync(
                cancellationToken);

        await _connectionFactory.VerifyServerIdentityAsync(
            connection,
            cancellationToken);

        if (!string.Equals(
                connection.Database,
                "master",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Post-restore verification requires " +
                "a master database connection.");
        }

        await using var command = connection.CreateCommand();

        command.CommandTimeout = 30;

        command.CommandText = """
        WITH NewRestoreHistory AS
        (
            SELECT
                rh.restore_history_id,
                rh.restore_type,
                rh.recovery,
                rh.backup_set_id,
                bs.backup_set_uuid,
                bs.database_name,
                bs.type AS backup_type,
                bs.position,
                bs.has_backup_checksums,
                bs.is_copy_only,
                bs.is_damaged
            FROM msdb.dbo.restorehistory AS rh
            LEFT JOIN msdb.dbo.backupset AS bs
                ON rh.backup_set_id = bs.backup_set_id
            WHERE rh.destination_database_name = @DatabaseName
              AND rh.restore_history_id > @PreviousHistoryId
              AND (
                    rh.restore_type IS NULL
                    OR rh.restore_type <> 'V'
                  )
        )
        SELECT CASE
            WHEN EXISTS
            (
                SELECT 1
                FROM sys.databases
                WHERE name = @DatabaseName
                  AND state_desc = N'ONLINE'
                  AND user_access_desc = N'MULTI_USER'
                  AND is_read_only = 0
                  AND source_database_id IS NULL
            )
            AND HAS_DBACCESS(@DatabaseName) = 1
            AND
            (
                SELECT COUNT_BIG(*)
                FROM NewRestoreHistory
            ) = 1
            AND EXISTS
            (
                SELECT 1
                FROM NewRestoreHistory
                WHERE restore_type = 'D'
                  AND recovery = 1
                  AND backup_set_uuid = @ExpectedBackupSetGuid
                  AND database_name = @DatabaseName
                  AND backup_type = 'D'
                  AND position = 1
                  AND has_backup_checksums = 1
                  AND is_copy_only = 1
                  AND is_damaged = 0
            )
            THEN 1
            ELSE 0
        END;
        """;

        command.Parameters.Add(
            "@DatabaseName",
            SqlDbType.NVarChar,
            128).Value = _connectionFactory.DatabaseName;

        command.Parameters.Add(
            "@PreviousHistoryId",
            SqlDbType.Int).Value = previousRestoreHistoryId;

        command.Parameters.Add(
            "@ExpectedBackupSetGuid",
            SqlDbType.UniqueIdentifier).Value =
            expectedBackupSetGuid;

        var result = await command.ExecuteScalarAsync(
            cancellationToken);

        if (result is null ||
            result == DBNull.Value ||
            Convert.ToInt32(result) != 1)
        {
            throw new InvalidOperationException(
                "Post-restore database verification failed. " +
                "Database availability, restore history, " +
                "backup identity or backup integrity " +
                "requires manual review.");
        }
    }
}