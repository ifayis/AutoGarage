using System.Data;
using AutoGarage.Infrastructure.Backups.Options;
using Microsoft.Data.SqlClient;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupTerminationGuard
    : ISqlBackupTerminationGuard
{
    private readonly SqlBackupConnectionFactory
        _connectionFactory;

    private readonly TimeSpan
        _verificationTimeout;

    private readonly TimeSpan
        _pollingInterval;

    public SqlBackupTerminationGuard(
        SqlBackupConnectionFactory connectionFactory,
        SqlServerBackupOptions options)
    {
        ArgumentNullException.ThrowIfNull(
            connectionFactory);

        ArgumentNullException.ThrowIfNull(
            options);

        options.Validate();

        _connectionFactory = connectionFactory;

        _verificationTimeout =
            TimeSpan.FromSeconds(
                options.TerminationVerificationTimeoutSeconds);

        _pollingInterval =
            TimeSpan.FromMilliseconds(
                options.TerminationPollingIntervalMilliseconds);
    }

    public async Task<SqlBackupExecutionIdentity> CaptureAsync(
        SqlConnection executionConnection,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(
            executionConnection);

        cancellationToken.ThrowIfCancellationRequested();

        if (executionConnection.State != ConnectionState.Open)
        {
            throw new InvalidOperationException(
                "The SQL execution connection must be open.");
        }

        await using var command =
            executionConnection.CreateCommand();

        command.CommandTimeout = 10;

        command.CommandText = """
            SELECT
                c.session_id,
                c.connection_id,
                s.login_time,
                CONVERT(nvarchar(128),
                    SERVERPROPERTY('ServerName')),
                i.sqlserver_start_time
            FROM sys.dm_exec_connections AS c
            INNER JOIN sys.dm_exec_sessions AS s
                ON s.session_id = c.session_id
            CROSS JOIN sys.dm_os_sys_info AS i
            WHERE c.session_id = @@SPID
              AND c.parent_connection_id IS NULL;
            """;

        await using var reader =
            await command.ExecuteReaderAsync(
                cancellationToken);

        if (!await reader.ReadAsync(
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Unable to capture the SQL backup " +
                "execution connection identity.");
        }

        for (var index = 0; index < 5; index++)
        {
            if (reader.IsDBNull(index))
            {
                throw new InvalidDataException(
                    "SQL execution identity contains " +
                    "an unexpected NULL value.");
            }
        }

        var identity =
            new SqlBackupExecutionIdentity(
                SessionId:
                    Convert.ToInt32(reader.GetValue(0)),

                ConnectionId:
                    reader.GetGuid(1),

                SessionLoginTime:
                    reader.GetDateTime(2),

                ServerName:
                    reader.GetString(3),

                ServerStartTime:
                    reader.GetDateTime(4));

        if (await reader.ReadAsync(
                cancellationToken))
        {
            throw new InvalidDataException(
                "Multiple SQL execution identities " +
                "were returned.");
        }

        ValidateIdentity(identity);

        if (identity.SessionId !=
            executionConnection.ServerProcessId)
        {
            throw new InvalidDataException(
                "SQL execution session identity mismatch.");
        }

        return identity;
    }

    public async Task<SqlBackupTerminationResult>
        ConfirmTerminationAsync(
            SqlBackupExecutionIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);

        ValidateIdentity(identity);

        using var verificationCancellation =
            new CancellationTokenSource(
                _verificationTimeout);

        var token =
            verificationCancellation.Token;

        try
        {
            await using var observer =
                await _connectionFactory.OpenAsync(token);

            await EnsureMonitoringPermissionAsync(
                observer,
                token);

            while (true)
            {
                token.ThrowIfCancellationRequested();

                var observation =
                    await ObserveExecutionAsync(
                        observer,
                        identity,
                        token);

                token.ThrowIfCancellationRequested();

                if (!observation.ServerMatches)
                {
                    return new SqlBackupTerminationResult(
                        SqlBackupTerminationStatus
                            .ServerIdentityChanged,

                        "The SQL Server identity or startup " +
                        "time changed during verification.");
                }

                if (!observation.ConnectionExists &&
                    !observation.SessionExists &&
                    !observation.RequestExists)
                {
                    return new SqlBackupTerminationResult(
                        SqlBackupTerminationStatus.Confirmed,

                        "The original SQL execution connection, " +
                        "session and associated requests " +
                        "are no longer visible.");
                }

                await Task.Delay(
                    _pollingInterval,
                    token);
            }
        }
        catch (OperationCanceledException exception)
            when (verificationCancellation.IsCancellationRequested)
        {
            return new SqlBackupTerminationResult(
                SqlBackupTerminationStatus.TimedOut,

                "SQL execution termination could not " +
                "be confirmed within the verification timeout.",

                exception);
        }
        catch (SqlException exception)
            when (verificationCancellation.IsCancellationRequested)
        {
            return new SqlBackupTerminationResult(
                SqlBackupTerminationStatus.TimedOut,

                "The SQL termination verification deadline " +
                "expired while a SQL operation was executing.",

                exception);
        }
        catch (Exception exception)
        {
            return new SqlBackupTerminationResult(
                SqlBackupTerminationStatus.MonitoringFailed,

                "SQL execution termination verification failed.",

                exception);
        }
    }

    private static async Task
        EnsureMonitoringPermissionAsync(
            SqlConnection observer,
            CancellationToken cancellationToken)
    {
        await using var command =
            observer.CreateCommand();

        command.CommandTimeout = 10;

        command.CommandText = """
            SELECT CONVERT(int,
                CASE
                    WHEN IS_SRVROLEMEMBER('sysadmin') = 1
                        THEN 1

                    WHEN HAS_PERMS_BY_NAME(
                        NULL,
                        NULL,
                        'VIEW SERVER PERFORMANCE STATE') = 1
                        THEN 1

                    ELSE 0
                END);
            """;

        var result =
            await command.ExecuteScalarAsync(
                cancellationToken);

        if (result is not int permission ||
            permission != 1)
        {
            throw new UnauthorizedAccessException(
                "The SQL observer does not have the " +
                "required SQL Server monitoring permission.");
        }
    }

    private static async Task<ExecutionObservation>
        ObserveExecutionAsync(
            SqlConnection observer,
            SqlBackupExecutionIdentity identity,
            CancellationToken cancellationToken)
    {
        await using var command =
            observer.CreateCommand();

        command.CommandTimeout = 10;

        command.CommandText = """
        SELECT
            CAST(
                CASE
                    WHEN CONVERT(nvarchar(128),
                        SERVERPROPERTY('ServerName')) = @ServerName
                     AND i.sqlserver_start_time = @ServerStartTime
                    THEN 1
                    ELSE 0
                END AS bit
            ) AS ServerMatches,

            CAST(
                CASE
                    WHEN EXISTS
                    (
                        SELECT 1
                        FROM sys.dm_exec_connections AS c
                        WHERE c.connection_id = @ConnectionId
                           OR c.parent_connection_id = @ConnectionId
                    )
                    THEN 1
                    ELSE 0
                END AS bit
            ) AS ConnectionExists,

            CAST(
                CASE
                    WHEN EXISTS
                    (
                        SELECT 1
                        FROM sys.dm_exec_sessions AS s
                        WHERE s.session_id = @SessionId
                          AND s.login_time = @SessionLoginTime
                    )
                    THEN 1
                    ELSE 0
                END AS bit
            ) AS SessionExists,

            CAST(
                CASE
                    WHEN EXISTS
                    (
                        SELECT 1
                        FROM sys.dm_exec_requests AS r
                        WHERE r.connection_id = @ConnectionId

                           OR EXISTS
                           (
                               SELECT 1
                               FROM sys.dm_exec_connections AS c
                               WHERE c.connection_id = r.connection_id
                                 AND c.parent_connection_id = @ConnectionId
                           )

                           OR EXISTS
                           (
                               SELECT 1
                               FROM sys.dm_exec_sessions AS s
                               WHERE s.session_id = r.session_id
                                 AND s.session_id = @SessionId
                                 AND s.login_time = @SessionLoginTime
                           )
                    )
                    THEN 1
                    ELSE 0
                END AS bit
            ) AS RequestExists

        FROM sys.dm_os_sys_info AS i;
        """;

        command.Parameters.Add(
            "@SessionId",
            SqlDbType.Int).Value =
                identity.SessionId;

        command.Parameters.Add(
            "@ConnectionId",
            SqlDbType.UniqueIdentifier).Value =
                identity.ConnectionId;

        command.Parameters.Add(
            "@SessionLoginTime",
            SqlDbType.DateTime).Value =
                identity.SessionLoginTime;

        command.Parameters.Add(
            "@ServerName",
            SqlDbType.NVarChar,
            128).Value =
                identity.ServerName;

        command.Parameters.Add(
            "@ServerStartTime",
            SqlDbType.DateTime).Value =
                identity.ServerStartTime;

        await using var reader =
            await command.ExecuteReaderAsync(
                cancellationToken);

        if (!await reader.ReadAsync(
                cancellationToken))
        {
            throw new InvalidOperationException(
                "SQL execution observation returned no result.");
        }

        for (var index = 0; index < 4; index++)
        {
            if (reader.IsDBNull(index))
            {
                throw new InvalidDataException(
                    "SQL execution observation contains " +
                    "an unexpected NULL value.");
            }
        }

        var observation =
            new ExecutionObservation(
                ServerMatches: reader.GetBoolean(0),

                ConnectionExists: reader.GetBoolean(1),

                SessionExists: reader.GetBoolean(2),

                RequestExists: reader.GetBoolean(3));

        if (await reader.ReadAsync(
                cancellationToken))
        {
            throw new InvalidDataException(
                "Multiple SQL execution observations " +
                "were returned.");
        }

        return observation;
    }

    private static void ValidateIdentity(
        SqlBackupExecutionIdentity identity)
    {
        if (identity.SessionId <= 0 ||
            identity.ConnectionId == Guid.Empty ||
            identity.SessionLoginTime == default ||
            identity.ServerStartTime == default ||
            string.IsNullOrWhiteSpace(identity.ServerName) ||
            identity.ServerName.Length > 128)
        {
            throw new ArgumentException(
                "Invalid SQL backup execution identity.",
                nameof(identity));
        }
    }

    private sealed record ExecutionObservation(
        bool ServerMatches,
        bool ConnectionExists,
        bool SessionExists,
        bool RequestExists);
}