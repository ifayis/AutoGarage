using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

[Collection("SqlServerBackup")]
[Trait("Category", "SqlServerBackup")]
public sealed class SqlBackupTerminationGuardTests
{
    private const string TestDatabase =
        "AutoGarage_BackupTests";

    private const string TestConnectionString =
        @"Server=localhost\SQLEXPRESS;" +
        "Database=AutoGarage_BackupTests;" +
        "Integrated Security=True;" +
        "TrustServerCertificate=True;";

    private sealed class GuardTestContext
    {
        public SqlServerBackupOptions Options { get; }

        public SqlBackupConnectionFactory
            ConnectionFactory
        { get; }

        public SqlBackupTerminationGuard Guard { get; }

        public GuardTestContext()
        {
            if (!string.Equals(
                    Environment.GetEnvironmentVariable(
                        "AUTOGARAGE_RUN_SQL_BACKUP_TESTS"),
                    "1",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Native SQL backup tests are disabled.");
            }

            Options = new SqlServerBackupOptions
            {
                BackupCommandTimeoutSeconds = 120,

                VerificationCommandTimeoutSeconds = 120,

                ConnectionTimeoutSeconds = 5,

                TerminationVerificationTimeoutSeconds = 5,

                TerminationPollingIntervalMilliseconds = 100
            };

            var configuration =
                new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:AutoGarageDb"] =
                                TestConnectionString
                        })
                    .Build();

            ConnectionFactory =
                new SqlBackupConnectionFactory(
                    configuration,
                    Options);

            if (!string.Equals(
                    ConnectionFactory.DatabaseName,
                    TestDatabase,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Termination tests must use " +
                    "the dedicated test configuration.");
            }

            Guard =
                new SqlBackupTerminationGuard(
                    ConnectionFactory,
                    Options);
        }
    }

    [Fact]
    public async Task
        SQL99_CaptureAsync_ReturnsValidExecutionIdentity()
    {
        var context =
            new GuardTestContext();

        await using var connection =
            await context.ConnectionFactory.OpenAsync();

        var identity =
            await context.Guard.CaptureAsync(connection);

        Assert.Equal(
            connection.ServerProcessId,
            identity.SessionId);

        Assert.NotEqual(
            Guid.Empty,
            identity.ConnectionId);

        Assert.NotEqual(
            default(DateTime),
            identity.SessionLoginTime);

        Assert.NotEqual(
            default(DateTime),
            identity.ServerStartTime);

        Assert.False(
            string.IsNullOrWhiteSpace(
                identity.ServerName));
    }

    [Fact]
    public async Task
        SQL100_CaptureAsync_RejectsClosedConnection()
    {
        var context =
            new GuardTestContext();

        await using var connection =
            new SqlConnection(TestConnectionString);

        await Assert.ThrowsAsync<
            InvalidOperationException>(() =>
                context.Guard.CaptureAsync(
                    connection));
    }

    [Fact]
    public async Task
        SQL101_CaptureAsync_RespectsPreCancelledToken()
    {
        var context =
            new GuardTestContext();

        await using var connection =
            await context.ConnectionFactory.OpenAsync();

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                context.Guard.CaptureAsync(
                    connection,
                    cancellation.Token));
    }

    [Fact]
    public async Task
        SQL102_DisposedConnection_TerminationConfirmed()
    {
        var context =
            new GuardTestContext();

        SqlBackupExecutionIdentity identity;

        await using (var connection =
            await context.ConnectionFactory.OpenAsync())
        {
            identity =
                await context.Guard.CaptureAsync(
                    connection);
        }

        var result =
            await context.Guard.ConfirmTerminationAsync(
                identity);

        Assert.True(
            result.IsConfirmed,
            $"{result.Status}: {result.Message} " +
            $"{result.Error}");

        Assert.Equal(
            SqlBackupTerminationStatus.Confirmed,
            result.Status);

        Assert.Null(result.Error);
    }

    [Fact]
    public async Task
        SQL103_OpenIdleConnection_PreventsConfirmation()
    {
        var context =
            new GuardTestContext();

        await using var connection =
            await context.ConnectionFactory.OpenAsync();

        var identity =
            await context.Guard.CaptureAsync(
                connection);

        var result =
            await context.Guard.ConfirmTerminationAsync(
                identity);

        Assert.False(result.IsConfirmed);

        Assert.True(
            result.Status ==
                SqlBackupTerminationStatus.TimedOut,

            $"Expected: {SqlBackupTerminationStatus.TimedOut}" +
            $"{Environment.NewLine}" +
            $"Actual: {result.Status}" +
            $"{Environment.NewLine}" +
            $"Message: {result.Message}" +
            $"{Environment.NewLine}" +
            $"Underlying exception: {result.Error}");

        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task
        SQL104_ActiveSqlRequest_PreventsConfirmation()
    {
        var context =
            new GuardTestContext();

        SqlBackupExecutionIdentity identity;

        await using (var connection =
            await context.ConnectionFactory.OpenAsync())
        {
            identity =
                await context.Guard.CaptureAsync(
                    connection);

            await using var observer =
                await context.ConnectionFactory.OpenAsync();

            using var cancellation =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(60));

            await using var command =
                connection.CreateCommand();

            command.CommandTimeout = 120;

            command.CommandText = """
                WAITFOR DELAY '00:01:00';
                """;

            var executor =
                new SqlBackupCommandExecutor();

            var operation =
                executor.ExecuteAsync(
                    command,
                    cancellation.Token);

            try
            {
                await WaitForActiveRequestAsync(
                    observer,
                    identity);

                Assert.False(operation.IsCompleted);

                var result =
                    await context.Guard
                        .ConfirmTerminationAsync(identity);

                Assert.False(result.IsConfirmed);

                Assert.True(
                    result.Status ==
                        SqlBackupTerminationStatus.TimedOut,

                    $"Expected: {SqlBackupTerminationStatus.TimedOut}" +
                    $"{Environment.NewLine}" +
                    $"Actual: {result.Status}" +
                    $"{Environment.NewLine}" +
                    $"Message: {result.Message}" +
                    $"{Environment.NewLine}" +
                    $"Underlying exception: {result.Error}");

                Assert.False(operation.IsCompleted);
            }
            finally
            {
                cancellation.Cancel();

                try
                {
                    await operation.WaitAsync(
                        TimeSpan.FromSeconds(30));
                }
                catch (OperationCanceledException)
                {
                }
                catch (SqlException exception)
                    when (IsExpectedCancellation(
                        exception,
                        cancellation.Token))
                {
                }
            }
        }

        Console.WriteLine(
            "[SQL104] Execution connection scope exited.");

        Console.WriteLine(
            "[SQL104] Starting final termination verification.");

        var finalResult =
            await context.Guard.ConfirmTerminationAsync(
                identity);

        Console.WriteLine(
            $"[SQL104] Final status: {finalResult.Status}");

        Console.WriteLine(
            $"[SQL104] Final message: {finalResult.Message}");

        Console.WriteLine(
            $"[SQL104] Final error: {finalResult.Error}");

        Assert.True(
            finalResult.IsConfirmed,
            $"{finalResult.Status}: " +
            $"{finalResult.Message} " +
            $"{finalResult.Error}");
    }

    [Fact]
    public async Task
        SQL105_DifferentServerIdentity_PreventsConfirmation()
    {
        var context =
            new GuardTestContext();

        SqlBackupExecutionIdentity identity;

        await using (var connection =
            await context.ConnectionFactory.OpenAsync())
        {
            identity =
                await context.Guard.CaptureAsync(
                    connection);
        }

        var mismatchedIdentity =
            identity with
            {
                ServerName = "AutoGarage_Invalid_Server"
            };

        var result =
            await context.Guard.ConfirmTerminationAsync(
                mismatchedIdentity);

        Assert.False(result.IsConfirmed);

        Assert.Equal(
            SqlBackupTerminationStatus.ServerIdentityChanged,
            result.Status);
    }

    [Fact]
    public async Task
        SQL106_ObserverConnectionFailure_ReturnsMonitoringFailed()
    {
        var context =
            new GuardTestContext();

        SqlBackupExecutionIdentity identity;

        await using (var connection =
            await context.ConnectionFactory.OpenAsync())
        {
            identity =
                await context.Guard.CaptureAsync(
                    connection);
        }

        var unavailableInstance =
            $"localhost\\AG_{Guid.NewGuid():N}"[..24];

        var builder =
            new SqlConnectionStringBuilder(
                TestConnectionString)
            {
                DataSource = unavailableInstance
            };

        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:AutoGarageDb"] =
                            builder.ConnectionString
                    })
                .Build();

        var options =
            new SqlServerBackupOptions
            {
                ConnectionTimeoutSeconds = 5,

                TerminationVerificationTimeoutSeconds = 15,

                TerminationPollingIntervalMilliseconds = 100
            };

        var unavailableFactory =
            new SqlBackupConnectionFactory(
                configuration,
                options);

        var guard =
            new SqlBackupTerminationGuard(
                unavailableFactory,
                options);

        var result =
            await guard.ConfirmTerminationAsync(
                identity);

        Assert.False(result.IsConfirmed);

        Assert.Equal(
            SqlBackupTerminationStatus.MonitoringFailed,
            result.Status);

        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task
        SQL107_InvalidExecutionIdentity_IsRejected()
    {
        var context =
            new GuardTestContext();

        var invalidIdentity =
            new SqlBackupExecutionIdentity(
                SessionId: 0,

                ConnectionId: Guid.Empty,

                SessionLoginTime: default,

                ServerName: string.Empty,

                ServerStartTime: default);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Guard.ConfirmTerminationAsync(
                invalidIdentity));
    }

    private static async Task WaitForActiveRequestAsync(
        SqlConnection observer,
        SqlBackupExecutionIdentity identity)
    {
        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(20));

        try
        {
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();

                await using var command =
                    observer.CreateCommand();

                command.CommandTimeout = 10;

                command.CommandText = """
                    SELECT COUNT_BIG(*)
                    FROM sys.dm_exec_requests
                    WHERE session_id = @SessionId
                      AND connection_id = @ConnectionId
                      AND command = N'WAITFOR';
                    """;

                command.Parameters.Add(
                    "@SessionId",
                    System.Data.SqlDbType.Int).Value =
                        identity.SessionId;

                command.Parameters.Add(
                    "@ConnectionId",
                    System.Data.SqlDbType.UniqueIdentifier).Value =
                        identity.ConnectionId;

                var result =
                    await command.ExecuteScalarAsync(
                        timeout.Token);

                if (result is long count && count > 0)
                {
                    return;
                }

                await Task.Delay(
                    TimeSpan.FromMilliseconds(100),
                    timeout.Token);
            }
        }
        catch (OperationCanceledException)
            when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException(
                "The active SQL WAITFOR request " +
                "could not be observed.");
        }
    }

    private static bool IsExpectedCancellation(
        SqlException exception,
        CancellationToken cancellationToken)
    {
        if (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        foreach (SqlError error in exception.Errors)
        {
            if (error.Number == -2)
            {
                return false;
            }
        }

        return exception.Message.Contains(
            "Operation cancelled by user",
            StringComparison.OrdinalIgnoreCase)
            ||
            exception.Message.Contains(
                "Operation canceled by user",
                StringComparison.OrdinalIgnoreCase);
    }
}