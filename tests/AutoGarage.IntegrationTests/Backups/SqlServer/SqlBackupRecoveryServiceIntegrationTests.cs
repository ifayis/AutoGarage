
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

[Collection("SqlServerBackup")]
public sealed class SqlBackupRecoveryServiceIntegrationTests
{
    private const string DatabaseName =
        "AutoGarage_BackupTests";

    private const string ConnectionString =
        @"Server=localhost\SQLEXPRESS;" +
        "Database=AutoGarage_BackupTests;" +
        "Integrated Security=True;" +
        "TrustServerCertificate=True;";

    private sealed class TestExecutor
        : ISqlBackupCommandExecutor
    {
        private readonly Func<
            SqlCommand,
            CancellationToken,
            Task> _execute;

        public TestExecutor(
            Func<SqlCommand, CancellationToken, Task> execute)
        {
            _execute = execute;
        }

        public Task ExecuteAsync(
            SqlCommand command,
            CancellationToken token = default)
        {
            return _execute(command, token);
        }
    }

    private sealed class TestContext : IAsyncDisposable
    {
        public SqlBackupConnectionFactory Factory { get; }
        public SqlBackupPathValidator Validator { get; }
        public SqlServerBackupOptions Options { get; }
        public SqlBackupRecoveryJournal Journal { get; }
        public SqlBackupRecoveryGate Gate { get; }
        public string BackupPath { get; }

        private readonly string _journalDirectory;

        public TestContext()
        {
            if (Environment.GetEnvironmentVariable(
                    "AUTOGARAGE_RUN_SQL_BACKUP_TESTS") != "1")
            {
                throw new InvalidOperationException(
                    "Set AUTOGARAGE_RUN_SQL_BACKUP_TESTS=1.");
            }

            var testRoot = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage-SQLRecovery-" + Guid.NewGuid().ToString("N"));

            var storageOptions = new BackupStorageOptions
            {
                RootDirectory = testRoot
            };

            Directory.CreateDirectory(storageOptions.SqlStagingDirectory);

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:AutoGarageDb"] =
                            ConnectionString
                    })
                .Build();

            Options = new SqlServerBackupOptions
            {
                BackupCommandTimeoutSeconds = 120,
                VerificationCommandTimeoutSeconds = 120,
                ConnectionTimeoutSeconds = 15
            };

            Factory = new SqlBackupConnectionFactory(
                configuration, Options);

            if (Factory.DatabaseName != DatabaseName)
            {
                throw new InvalidOperationException(
                    "Unexpected integration test database.");
            }

            Validator = new SqlBackupPathValidator(storageOptions);

            BackupPath = Validator.CreateBackupPath(Guid.NewGuid());

            Validator.ValidateForCreation(BackupPath);

            _journalDirectory = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage-C76B4-" +
                Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(_journalDirectory);

            Journal = new SqlBackupRecoveryJournal(
                _journalDirectory);

            var stagingDirectory =
                Path.GetDirectoryName(BackupPath)
                ?? throw new InvalidOperationException(
                    "Missing SQL staging directory.");

            Gate = new SqlBackupRecoveryGate(
                Journal,
                new SqlStagingRecoveryInspector(
                    stagingDirectory));
        }

        public SqlServerBackupService CreateService(
            ISqlBackupCommandExecutor executor)
        {
            return new SqlServerBackupService(
                Factory,
                Validator,
                Options,
                executor,
                new SqlBackupTerminationGuard(
                    Factory, Options),
                Journal,
                Gate);
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                var cleanup = new SqlBackupFileCleanup(
                    Validator);

                await cleanup.DeleteAsync(BackupPath);
            }
            finally
            {
                if (Directory.Exists(_journalDirectory))
                {
                    Directory.Delete(
                        _journalDirectory,
                        recursive: true);
                }
            }
        }
    }

    [Fact]
    public async Task
        SQL155_Success_PersistsIdentityAndCompletesJournal()
    {
        await using var context = new TestContext();

        var executor = new TestExecutor(
            async (command, token) =>
            {
                await File.WriteAllBytesAsync(
                    context.BackupPath,
                    new byte[] { 1, 2, 3, 4 },
                    token);
            });

        var service = context.CreateService(executor);

        await service.CreateFullBackupAsync(
            context.BackupPath);

        var record = Assert.Single(
            context.Journal.Inspect());

        Assert.Equal(
            SqlBackupJournalState.Completed,
            record.State);

        var identity =
            context.Journal.ReadExecutionIdentity(
                record.OperationId);

        Assert.NotNull(identity);
        Assert.True(identity.SessionId > 0);
        Assert.NotEqual(
            Guid.Empty,
            identity.ConnectionId);

        Assert.True(File.Exists(
            context.BackupPath));
    }

    [Fact]
    public async Task
        SQL156_Failure_PreservesPendingJournalAndException()
    {
        await using var context = new TestContext();

        var original = new InvalidOperationException(
            "Injected execution failure.");

        var executor = new TestExecutor(
            (command, token) => throw original);

        var service = context.CreateService(executor);

        var actual = await Assert.ThrowsAsync<
            InvalidOperationException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath));

        Assert.Same(original, actual);

        var record = Assert.Single(
            context.Journal.Inspect());

        Assert.Equal(
            SqlBackupJournalState.Pending,
            record.State);

        Assert.NotNull(
            context.Journal.ReadExecutionIdentity(
                record.OperationId));

        Assert.Equal(
            true,
            actual.Data["BackupRecoveryPending"]);

        Assert.Equal(
            record.OperationId,
            actual.Data["BackupRecoveryOperationId"]);

        Assert.Throws<InvalidOperationException>(
            context.Gate.RequireSafeToStart);
    }

    [Fact]
    public async Task
        SQL157_PendingJournal_BlocksNextBackup()
    {
        await using var context = new TestContext();

        var original = new InvalidOperationException(
            "Injected first failure.");

        var firstExecutor = new TestExecutor(
            (command, token) => throw original);

        var firstService = context.CreateService(
            firstExecutor);

        await Assert.ThrowsAsync<
            InvalidOperationException>(() =>
                firstService.CreateFullBackupAsync(
                    context.BackupPath));

        var restartedGate = new SqlBackupRecoveryGate(
            context.Journal,
            new SqlStagingRecoveryInspector(
                Path.GetDirectoryName(
                    context.BackupPath)!));

        Assert.Throws<InvalidOperationException>(
            restartedGate.RequireSafeToStart);

        var secondExecutionReached = false;

        var secondExecutor = new TestExecutor(
            (command, token) =>
            {
                secondExecutionReached = true;
                return Task.CompletedTask;
            });

        var secondService = context.CreateService(
            secondExecutor);

        var nextPath = context.Validator.CreateBackupPath(
            Guid.NewGuid());

        await Assert.ThrowsAsync<
            InvalidOperationException>(() =>
                secondService.CreateFullBackupAsync(nextPath));

        Assert.False(secondExecutionReached);
        Assert.False(File.Exists(nextPath));
    }
}
