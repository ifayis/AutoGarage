
using System;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;
using Xunit.Abstractions;

namespace AutoGarage.IntegrationTests.ResourceDependent.SqlServer;

[Collection("SqlServerBackup")]
[Trait("Category", "NativeCancellationResourceDependent")]
public sealed class SqlNativeCancellationResourceTests
{
    private const string DatabaseName =
        "AutoGarage_CancelTests";

    private const string TestConnectionString =
        @"Server=localhost\SQLEXPRESS;" +
        "Database=AutoGarage_CancelTests;" +
        "Integrated Security=True;" +
        "TrustServerCertificate=True;";

    private readonly ITestOutputHelper _output;

    public SqlNativeCancellationResourceTests(
        ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task
        SQL123_RealNativeBackup_CancellationRequiresObservation()
    {
        Assert.Equal(
            "1",
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_RUN_NATIVE_CANCEL_TESTS"));

        var options = new SqlServerBackupOptions
        {
            BackupCommandTimeoutSeconds = 120,
            VerificationCommandTimeoutSeconds = 120,
            ConnectionTimeoutSeconds = 15
        };

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new System.Collections.Generic.Dictionary<string, string?>
                {
                    ["ConnectionStrings:AutoGarageDb"] =
                        TestConnectionString
                })
            .Build();

        var factory = new SqlBackupConnectionFactory(
            configuration,
            options);

        Assert.Equal(
            DatabaseName,
            factory.DatabaseName);

        var validator = new SqlBackupPathValidator(
            new BackupStorageOptions());

        var backupPath = validator.CreateBackupPath(
            Guid.NewGuid());

        validator.ValidateForCreation(backupPath);

        var service = new SqlServerBackupService(
            factory,
            validator,
            options);

        using var cancellation =
            new CancellationTokenSource();

        var observerBuilder =
            new SqlConnectionStringBuilder(
                TestConnectionString)
            {
                InitialCatalog = "master",
                ApplicationName =
                    "AutoGarage.NativeCancelObserver",
                Pooling = false,
                ConnectTimeout = 15
            };

        await using var observer =
            new SqlConnection(
                observerBuilder.ConnectionString);

        await observer.OpenAsync();

        // Confirm the disposable test database exists.
        await using (var check =
            observer.CreateCommand())
        {
            check.CommandTimeout = 10;

            check.CommandText = """
                SELECT COUNT_BIG(*)
                FROM sys.databases
                WHERE name = @Name
                  AND database_id > 4
                  AND state_desc = N'ONLINE'
                  AND source_database_id IS NULL;
                """;

            check.Parameters.Add(
                "@Name",
                SqlDbType.NVarChar,
                128).Value = DatabaseName;

            Assert.Equal(
                1L,
                Convert.ToInt64(
                    await check.ExecuteScalarAsync()));
        }

        // Confirm the process is not currently
        // reporting low physical or virtual memory.
        await using (var memory =
            observer.CreateCommand())
        {
            memory.CommandTimeout = 10;

            memory.CommandText = """
                SELECT
                    process_physical_memory_low,
                    process_virtual_memory_low
                FROM sys.dm_os_process_memory;
                """;

            await using var reader =
                await memory.ExecuteReaderAsync();

            Assert.True(await reader.ReadAsync());

            Assert.False(reader.GetBoolean(0),
                "SQL Server reports low physical memory.");

            Assert.False(reader.GetBoolean(1),
                "SQL Server reports low virtual memory.");
        }

        var backupTask = service.CreateFullBackupAsync(
            backupPath,
            cancellation.Token);

        var stopwatch = Stopwatch.StartNew();

        var observedActiveBackup = false;

        try
        {
            while (
                stopwatch.Elapsed <
                    TimeSpan.FromSeconds(6) &&
                !backupTask.IsCompleted)
            {
                if (await IsNativeBackupActiveAsync(
                    observer))
                {
                    observedActiveBackup = true;

                    _output.WriteLine(
                        "Active native BACKUP DATABASE observed.");

                    break;
                }

                await Task.Delay(50);
            }

            if (!observedActiveBackup)
            {
                // If it is still running, request cancellation.
                // Do not leave an unattended SQL operation.
                if (!backupTask.IsCompleted)
                {
                    cancellation.Cancel();
                }

                try
                {
                    await backupTask.WaitAsync(
                        TimeSpan.FromSeconds(150));
                }
                catch (Exception exception)
                {
                    _output.WriteLine(
                        "Operation result: " + exception);
                }

                Assert.Fail(
                    "INCONCLUSIVE: Native BACKUP DATABASE " +
                    "was not observed while running. " +
                    "This does not count as a passed " +
                    "cancellation test.");
            }

            cancellation.Cancel();

            Exception? originalFailure = null;

            try
            {
                await backupTask.WaitAsync(
                    TimeSpan.FromSeconds(150));
            }
            catch (Exception exception)
            {
                originalFailure = exception;
            }

            Assert.NotNull(originalFailure);

            var cancellationRelated =
                originalFailure is OperationCanceledException ||
                originalFailure is SqlException sqlException &&
                sqlException.Message.Contains(
                    "cancel",
                    StringComparison.OrdinalIgnoreCase);

            Assert.True(
                cancellationRelated,
                "Expected cancellation-related exception. " +
                "Actual: " + originalFailure);

            Assert.False(
                await IsNativeBackupActiveAsync(observer),
                "An active native backup request remains.");

            Assert.False(
                File.Exists(backupPath),
                "Plaintext backup file remains: " +
                backupPath);

            _output.WriteLine(
                "PASS: Native backup cancellation and " +
                "cleanup verified.");
        }
        finally
        {
            // Do not delete an uncertain failed backup.
            // Preserve it for termination investigation.
            if (File.Exists(backupPath))
            {
                _output.WriteLine(
                    "BACKUP FILE REQUIRES REVIEW: " +
                    backupPath);
            }
        }
    }

    private static async Task<bool>
        IsNativeBackupActiveAsync(
            SqlConnection observer)
    {
        await using var command =
            observer.CreateCommand();

        command.CommandTimeout = 5;

        command.CommandText = """
            SELECT TOP (1)
                r.session_id
            FROM sys.dm_exec_requests AS r
            INNER JOIN sys.dm_exec_sessions AS s
                ON s.session_id = r.session_id
            CROSS APPLY sys.dm_exec_sql_text(
                r.sql_handle) AS t
            WHERE r.command = N'BACKUP DATABASE'
              AND s.program_name =
                  N'AutoGarage.BackupEngine'
              AND CHARINDEX(
                  N'BACKUP DATABASE [AutoGarage_CancelTests]',
                  t.text
              ) > 0;
            """;

        var result =
            await command.ExecuteScalarAsync();

        return result is not null &&
               result != DBNull.Value;
    }
}
