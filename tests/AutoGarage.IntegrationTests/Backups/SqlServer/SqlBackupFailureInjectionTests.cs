using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Collections.Concurrent;
using System.Data;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

[Collection("SqlServerBackup")]
[Trait("Category", "SqlServerBackup")]
public sealed class SqlBackupFailureInjectionTests
{
    private const string TestDatabase =
        "AutoGarage_BackupTests";

    private const string TestConnectionString =
        @"Server=localhost\SQLEXPRESS;" +
        "Database=AutoGarage_BackupTests;" +
        "Integrated Security=True;" +
        "TrustServerCertificate=True;";

    private static readonly byte[] SampleContent =
    {
        10, 20, 30, 40, 50
    };

    private sealed class DelegateCommandExecutor
        : ISqlBackupCommandExecutor
    {
        private readonly Func<
            SqlCommand,
            CancellationToken,
            Task> _execute;

        public DelegateCommandExecutor(
            Func<
                SqlCommand,
                CancellationToken,
                Task> execute)
        {
            _execute = execute;
        }

        public Task ExecuteAsync(
            SqlCommand command,
            CancellationToken cancellationToken = default)
        {
            return _execute(
                command,
                cancellationToken);
        }
    } // new SqlServerBackupService(

    private sealed class FailureTestContext
        : IAsyncDisposable
    {
        public SqlBackupConnectionFactory
            ConnectionFactory
        { get; }

        public SqlBackupPathValidator
            PathValidator
        { get; }

        public SqlServerBackupOptions
            Options
        { get; }

        public ConcurrentBag<SqlBackupExecutionIdentity>
            ExecutionIdentities
        { get; } = new();

        public string BackupPath { get; }

        private readonly SqlBackupFileCleanup
            _cleanup;

        public FailureTestContext()
        {
            if (!string.Equals(
                    Environment.GetEnvironmentVariable(
                        "AUTOGARAGE_RUN_SQL_BACKUP_TESTS"),
                    "1",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Native SQL backup tests are disabled. " +
                    "Set AUTOGARAGE_RUN_SQL_BACKUP_TESTS=1.");
            }

            var configuration =
                new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:AutoGarageDb"] =
                                TestConnectionString
                        })
                    .Build();

            Options = new SqlServerBackupOptions
            {
                BackupCommandTimeoutSeconds = 120,
                VerificationCommandTimeoutSeconds = 120,
                ConnectionTimeoutSeconds = 15
            };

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
                    "Failure injection tests must use " +
                    "the dedicated test database.");
            }

            var storageOptions =
                new BackupStorageOptions();

            PathValidator =
                new SqlBackupPathValidator(
                    storageOptions);

            BackupPath =
                PathValidator.CreateBackupPath(
                    Guid.NewGuid());

            PathValidator.ValidateForCreation(
                BackupPath);

            _cleanup =
                new SqlBackupFileCleanup(
                    PathValidator);
        }

        private sealed class RecordingTerminationGuard
    : ISqlBackupTerminationGuard
        {
            private readonly FailureTestContext _context;

            private readonly SqlBackupTerminationGuard _inner;

            public int CaptureCalls { get; private set; }

            public int ConfirmationCalls { get; private set; }

            public SqlConnection? ExecutionConnection
            {
                get;
                private set;
            }

            public SqlBackupExecutionIdentity? Identity
            {
                get;
                private set;
            }

            public Action<SqlConnection>? BeforeCapture
            {
                get;
                set;
            }

            public Action? AfterCapture
            {
                get;
                set;
            }

            public Func<
                SqlBackupExecutionIdentity,
                Task<SqlBackupTerminationResult>>?
                ConfirmationOverride
            {
                get;
                set;
            }

            public RecordingTerminationGuard(
                FailureTestContext context)
            {
                _context = context;

                _inner = new SqlBackupTerminationGuard(
                    context.ConnectionFactory,
                    context.Options);
            }

            public async Task<SqlBackupExecutionIdentity>
                CaptureAsync(
                    SqlConnection executionConnection,
                    CancellationToken cancellationToken = default)
            {
                CaptureCalls++;

                ExecutionConnection = executionConnection;

                BeforeCapture?.Invoke(executionConnection);

                var identity =
                    await _inner.CaptureAsync(
                        executionConnection,
                        cancellationToken);

                Identity = identity;

                _context.ExecutionIdentities.Add(identity);

                AfterCapture?.Invoke();

                return identity;
            }

            public Task<SqlBackupTerminationResult>
                ConfirmTerminationAsync(
                    SqlBackupExecutionIdentity identity)
            {
                ConfirmationCalls++;

                if (ConfirmationOverride is not null)
                {
                    return ConfirmationOverride(identity);
                }

                return _inner.ConfirmTerminationAsync(
                    identity);
            }
        }


        public SqlServerBackupService CreateService(
            ISqlBackupCommandExecutor executor,
            ISqlBackupTerminationGuard? terminationGuard = null)
        {
            return new SqlServerBackupService(
                ConnectionFactory,
                PathValidator,
                Options,
                executor,
                terminationGuard ??
                    new RecordingTerminationGuard(this));
        }

        public SqlServerBackupService CreateNativeService()
        {
            return CreateService(
                new SqlBackupCommandExecutor());
        }

        public async ValueTask DisposeAsync()
        {
            if (!File.Exists(BackupPath))
            {
                return;
            }

            var realGuard =
                new SqlBackupTerminationGuard(
                    ConnectionFactory,
                    Options);

            foreach (var identity in ExecutionIdentities)
            {
                var result =
                    await realGuard.ConfirmTerminationAsync(
                        identity);

                if (result.Status !=
                    SqlBackupTerminationStatus.Confirmed)
                {
                    throw new InvalidOperationException(
                        "Test staging cleanup was deferred. " +
                        "SQL execution termination could not " +
                        "be confirmed. Preserved file: " +
                        BackupPath);
                }
            }

            await _cleanup.DeleteAsync(BackupPath);
        }
    }

    private static string GetCommandPath(
        SqlCommand command)
    {
        return Assert.IsType<string>(
            command.Parameters["@BackupPath"].Value);
    }

    private static void AssertReservedFile(
        SqlCommand command,
        string expectedPath)
    {
        var path = GetCommandPath(command);

        Assert.Equal(expectedPath, path);

        Assert.True(File.Exists(path));

        Assert.Equal(
            0L,
            new FileInfo(path).Length);
    }

    [Fact]
    public async Task
        SQL74_DestinationIsReservedBeforeExecution()
    {
        await using var context =
            new FailureTestContext();

        var executionReached = false;

        var executor = new DelegateCommandExecutor(
            async (command, token) =>
            {
                executionReached = true;

                AssertReservedFile(
                    command,
                    context.BackupPath);

                await File.WriteAllBytesAsync(
                    context.BackupPath,
                    SampleContent,
                    token);
            });

        var service =
            context.CreateService(executor);

        await service.CreateFullBackupAsync(
            context.BackupPath);

        Assert.True(executionReached);

        Assert.True(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
        SQL75_ExecutionFailure_RemovesReservedFile()
    {
        await using var context =
            new FailureTestContext();

        var executor = new DelegateCommandExecutor(
            (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                throw new InvalidOperationException(
                    "Injected execution failure.");
            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAsync<
            InvalidOperationException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath));

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
        SQL76_ExecutionFailure_RemovesPartialBackup()
    {
        await using var context =
            new FailureTestContext();

        var executor = new DelegateCommandExecutor(
            async (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                await File.WriteAllBytesAsync(
                    context.BackupPath,
                    SampleContent,
                    token);

                Assert.True(
                    new FileInfo(
                        context.BackupPath).Length > 0);

                throw new IOException(
                    "Injected partial backup failure.");
            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAsync<IOException>(() =>
            service.CreateFullBackupAsync(
                context.BackupPath));

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
        SQL77_RealSqlException_TriggersCleanup()
    {
        await using var context =
            new FailureTestContext();

        var executor = new DelegateCommandExecutor(
            async (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                command.CommandText = """
                    THROW 51001,
                        'AutoGarage injected SQL failure.',
                        1;
                    """;

                await command.ExecuteNonQueryAsync(
                    token);
            });

        var service =
            context.CreateService(executor);

        var exception =
            await Assert.ThrowsAsync<SqlException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath));

        Assert.Equal(
            51001,
            exception.Number);

        Assert.False(
            File.Exists(context.BackupPath));

        Assert.False(
            exception.Data.Contains(
                "BackupCleanupFailed"));
    }

    [Fact]
    public async Task
        SQL78_ExistingDestination_IsPreserved()
    {
        await using var context =
            new FailureTestContext();

        await File.WriteAllBytesAsync(
            context.BackupPath,
            SampleContent);

        var executionReached = false;

        var executor = new DelegateCommandExecutor(
            (command, token) =>
            {
                executionReached = true;

                throw new InvalidOperationException(
                    "Executor should not be reached.");
            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAsync<IOException>(() =>
            service.CreateFullBackupAsync(
                context.BackupPath));

        Assert.False(executionReached);

        Assert.True(
            File.Exists(context.BackupPath));

        var actualContent =
            await File.ReadAllBytesAsync(
                context.BackupPath);

        Assert.Equal(
            SampleContent,
            actualContent);
    }

    [Fact]
    public async Task
        SQL79_OriginalExecutionException_IsPreserved()
    {
        await using var context =
            new FailureTestContext();

        var originalException =
            new InvalidOperationException(
                "Original injected failure.");

        var executor = new DelegateCommandExecutor(
            (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                throw originalException;
            });

        var service =
            context.CreateService(executor);

        var actualException =
            await Assert.ThrowsAsync<
                InvalidOperationException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath));

        Assert.Same(
            originalException,
            actualException);

        Assert.False(
            File.Exists(context.BackupPath));

        Assert.False(
            actualException.Data.Contains(
                "BackupCleanupFailed"));
    }

    [Fact]
    public async Task
        SQL80_SuccessfulExecution_RetainsOutput()
    {
        await using var context =
            new FailureTestContext();

        var executor = new DelegateCommandExecutor(
            async (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                await File.WriteAllBytesAsync(
                    context.BackupPath,
                    SampleContent,
                    token);
            });

        var service =
            context.CreateService(executor);

        await service.CreateFullBackupAsync(
            context.BackupPath);

        Assert.True(
            File.Exists(context.BackupPath));

        Assert.Equal(
            SampleContent,
            await File.ReadAllBytesAsync(
                context.BackupPath));
    }

    [Fact]
    public async Task
        SQL81_EmptyOutput_IsRejectedAndRemoved()
    {
        await using var context =
            new FailureTestContext();

        var executor = new DelegateCommandExecutor(
            (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                return Task.CompletedTask;
            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAsync<
            InvalidDataException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath));

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
        SQL82_OperationLock_IsReleasedAfterFailure()
    {
        await using var context =
            new FailureTestContext();

        var failingExecutor =
            new DelegateCommandExecutor(
                (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    throw new InvalidOperationException(
                        "First operation failed.");
                });

        var failingService =
            context.CreateService(
                failingExecutor);

        await Assert.ThrowsAsync<
            InvalidOperationException>(() =>
                failingService.CreateFullBackupAsync(
                    context.BackupPath));

        Assert.False(
            File.Exists(context.BackupPath));

        var successfulExecutor =
            new DelegateCommandExecutor(
                async (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    await File.WriteAllBytesAsync(
                        context.BackupPath,
                        SampleContent,
                        token);
                });

        var successfulService =
            context.CreateService(
                successfulExecutor);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(30));

        await successfulService.CreateFullBackupAsync(
            context.BackupPath,
            timeout.Token);

        Assert.True(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
        SQL83_NativeBackup_SucceedsAfterInjectedFailure()
    {
        await using var context =
            new FailureTestContext();

        var executor =
            new DelegateCommandExecutor(
                (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    throw new InvalidOperationException(
                        "Injected failure before retry.");
                });

        var failingService =
            context.CreateService(executor);

        await Assert.ThrowsAsync<
            InvalidOperationException>(() =>
                failingService.CreateFullBackupAsync(
                    context.BackupPath));

        Assert.False(
            File.Exists(context.BackupPath));

        var nativeService =
            context.CreateNativeService();

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromMinutes(3));

        await nativeService.CreateFullBackupAsync(
            context.BackupPath,
            timeout.Token);

        Assert.True(
            File.Exists(context.BackupPath));

        Assert.True(
            new FileInfo(
                context.BackupPath).Length > 0);

        await nativeService.VerifyAsync(
            context.BackupPath,
            timeout.Token);

        var metadata =
            await nativeService.ReadMetadataAsync(
                context.BackupPath,
                timeout.Token);

        Assert.Equal(
            TestDatabase,
            metadata.DatabaseName);

        Assert.True(
            metadata.HasBackupChecksums);

        Assert.True(
            metadata.IsCopyOnly);

        Assert.False(
            metadata.IsDamaged);
    }

    [Fact]
    public async Task
    SQL84_PreCancelledOperation_CreatesNoFile()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        var executionReached = false;

        var executor = new DelegateCommandExecutor(
            (command, token) =>
            {
                executionReached = true;

                return Task.CompletedTask;
            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath,
                    cancellation.Token));

        Assert.False(executionReached);

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL85_CancellationAfterReservation_RemovesFile()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var executor = new DelegateCommandExecutor(
            (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                cancellation.Cancel();

                token.ThrowIfCancellationRequested();

                return Task.CompletedTask;
            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath,
                    cancellation.Token));

        Assert.True(
            cancellation.IsCancellationRequested);

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL86_ActiveExecutionCancellation_RemovesFile()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var executionStarted =
            new TaskCompletionSource<bool>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        var executor = new DelegateCommandExecutor(
            async (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                executionStarted.TrySetResult(true);

                await Task.Delay(
                    Timeout.InfiniteTimeSpan,
                    token);
            });

        var service =
            context.CreateService(executor);

        var operation =
            service.CreateFullBackupAsync(
                context.BackupPath,
                cancellation.Token);

        try
        {
            await executionStarted.Task.WaitAsync(
                TimeSpan.FromSeconds(30));

            Assert.True(
                File.Exists(context.BackupPath));

            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<
                OperationCanceledException>(() =>
                    operation.WaitAsync(
                        TimeSpan.FromSeconds(30)));

            Assert.False(
                File.Exists(context.BackupPath));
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
        }
    }

    [Fact]
    public async Task
    SQL87_PartialBackupCancellation_RemovesFile()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var executor = new DelegateCommandExecutor(
            async (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                await File.WriteAllBytesAsync(
                    context.BackupPath,
                    SampleContent,
                    token);

                Assert.True(
                    new FileInfo(
                        context.BackupPath).Length > 0);

                cancellation.Cancel();

                token.ThrowIfCancellationRequested();
            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath,
                    cancellation.Token));

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL88_CancellationAfterExecution_RemovesOutput()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var executorCompleted = false;

        var executor = new DelegateCommandExecutor(
            async (command, token) =>
            {
                AssertReservedFile(
                    command,
                    context.BackupPath);

                await File.WriteAllBytesAsync(
                    context.BackupPath,
                    SampleContent,
                    token);

                cancellation.Cancel();

                executorCompleted = true;

            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath,
                    cancellation.Token));

        Assert.True(executorCompleted);

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL89_CancelledOperation_PreservesExistingFile()
    {
        await using var context =
            new FailureTestContext();

        await File.WriteAllBytesAsync(
            context.BackupPath,
            SampleContent);

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        var executionReached = false;

        var executor = new DelegateCommandExecutor(
            (command, token) =>
            {
                executionReached = true;

                return Task.CompletedTask;
            });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath,
                    cancellation.Token));

        Assert.False(executionReached);

        Assert.True(
            File.Exists(context.BackupPath));

        Assert.Equal(
            SampleContent,
            await File.ReadAllBytesAsync(
                context.BackupPath));
    }

    [Fact]
    public async Task
    SQL90_WaitingForOperationLock_CanBeCancelled()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var operationLock =
            new SqlBackupOperationLock();

        using var lockTimeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(30));

        using var heldLock =
            await operationLock.AcquireAsync(
                lockTimeout.Token);

        var executionReached = false;

        var executor = new DelegateCommandExecutor(
            (command, token) =>
            {
                executionReached = true;

                return Task.CompletedTask;
            });

        var service =
            context.CreateService(executor);

        var operation =
            service.CreateFullBackupAsync(
                context.BackupPath,
                cancellation.Token);

        try
        {
            Assert.False(operation.IsCompleted);

            Assert.False(
                File.Exists(context.BackupPath));

            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<
                OperationCanceledException>(() =>
                    operation.WaitAsync(
                        TimeSpan.FromSeconds(30)));

            Assert.False(executionReached);

            Assert.False(
                File.Exists(context.BackupPath));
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
        }
    }

    [Fact]
    public async Task
    SQL91_OperationLock_IsReleasedAfterCancellation()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var cancellingExecutor =
            new DelegateCommandExecutor(
                (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    cancellation.Cancel();

                    token.ThrowIfCancellationRequested();

                    return Task.CompletedTask;
                });

        var service =
            context.CreateService(
                cancellingExecutor);

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath,
                    cancellation.Token));

        Assert.False(
            File.Exists(context.BackupPath));

        var successfulExecutor =
            new DelegateCommandExecutor(
                async (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    await File.WriteAllBytesAsync(
                        context.BackupPath,
                        SampleContent,
                        token);
                });

        var successfulService =
            context.CreateService(
                successfulExecutor);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(30));

        await successfulService.CreateFullBackupAsync(
            context.BackupPath,
            timeout.Token);

        Assert.Equal(
            SampleContent,
            await File.ReadAllBytesAsync(
                context.BackupPath));
    }

    [Fact]
    public async Task
    SQL92_NativeBackup_SucceedsAfterCancellation()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var executor =
            new DelegateCommandExecutor(
                async (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    await File.WriteAllBytesAsync(
                        context.BackupPath,
                        SampleContent,
                        token);

                    cancellation.Cancel();

                    token.ThrowIfCancellationRequested();
                });

        var service =
            context.CreateService(executor);

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath,
                    cancellation.Token));

        Assert.False(
            File.Exists(context.BackupPath));

        var nativeService =
            context.CreateNativeService();

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromMinutes(3));

        await nativeService.CreateFullBackupAsync(
            context.BackupPath,
            timeout.Token);

        await nativeService.VerifyAsync(
            context.BackupPath,
            timeout.Token);

        var metadata =
            await nativeService.ReadMetadataAsync(
                context.BackupPath,
                timeout.Token);

        Assert.Equal(
            TestDatabase,
            metadata.DatabaseName);

        Assert.True(
            metadata.HasBackupChecksums);

        Assert.True(
            metadata.IsCopyOnly);

        Assert.False(
            metadata.IsDamaged);

        Assert.True(
            metadata.BackupSizeBytes > 0);
    }

    [Fact]
    public async Task
    SQL93_OriginalCancellationException_IsPreserved()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var originalException =
            new OperationCanceledException(
                "Injected backup cancellation.",
                cancellation.Token);

        var executor =
            new DelegateCommandExecutor(
                (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    cancellation.Cancel();

                    throw originalException;
                });

        var service =
            context.CreateService(executor);

        var actualException =
            await Assert.ThrowsAnyAsync<
                OperationCanceledException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath,
                        cancellation.Token));

        Assert.Same(
            originalException,
            actualException);

        Assert.Equal(
            cancellation.Token,
            actualException.CancellationToken);

        Assert.False(
            actualException.Data.Contains(
                "BackupCleanupFailed"));

        Assert.False(
            File.Exists(context.BackupPath));
    }

    private sealed record SqlRequestIdentity(
    int SessionId,
    Guid ConnectionId);

    private static async Task<SqlRequestIdentity>
    ReadSqlRequestIdentityAsync(
        SqlConnection observer,
        int sessionId,
        CancellationToken cancellationToken)
    {
        await using var command =
            observer.CreateCommand();

        command.CommandTimeout = 10;

        command.CommandText = """
        SELECT connection_id
        FROM sys.dm_exec_connections
        WHERE session_id = @SessionId
          AND parent_connection_id IS NULL;
        """;

        command.Parameters.Add(
            "@SessionId",
            System.Data.SqlDbType.Int).Value = sessionId;

        var result =
            await command.ExecuteScalarAsync(
                cancellationToken);

        if (result is not Guid connectionId ||
            connectionId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Unable to identify the SQL execution connection. " +
                "Verify SQL Server monitoring permissions.");
        }

        return new SqlRequestIdentity(
            sessionId,
            connectionId);
    }

    private static async Task<bool>
    IsSqlWaitRequestActiveAsync(
        SqlConnection observer,
        SqlRequestIdentity identity,
        CancellationToken cancellationToken)
    {
        await using var command =
            observer.CreateCommand();

        command.CommandTimeout = 10;

        command.CommandText = """
        SELECT COUNT_BIG(*)
        FROM sys.dm_exec_requests AS r
        INNER JOIN sys.dm_exec_connections AS c
            ON c.connection_id = r.connection_id
        WHERE r.session_id = @SessionId
          AND c.connection_id = @ConnectionId
          AND r.command = N'WAITFOR';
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
                cancellationToken);

        return result is long count && count > 0;
    }

    private static async Task<bool>
    HasActiveSqlRequestAsync(
        SqlConnection observer,
        SqlRequestIdentity identity,
        CancellationToken cancellationToken)
    {
        await using var command =
            observer.CreateCommand();

        command.CommandTimeout = 10;

        command.CommandText = """
        SELECT COUNT_BIG(*)
        FROM sys.dm_exec_requests
        WHERE session_id = @SessionId
          AND connection_id = @ConnectionId;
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
                cancellationToken);

        return result is long count && count > 0;
    }

    private static async Task WaitForSqlConditionAsync(
    Func<CancellationToken, Task<bool>> condition,
    TimeSpan timeout,
    string failureMessage)
    {
        using var timeoutSource =
            new CancellationTokenSource(timeout);

        try
        {
            while (true)
            {
                timeoutSource.Token
                    .ThrowIfCancellationRequested();

                if (await condition(
                        timeoutSource.Token))
                {
                    return;
                }

                await Task.Delay(
                    TimeSpan.FromMilliseconds(100),
                    timeoutSource.Token);
            }
        }
        catch (OperationCanceledException)
            when (timeoutSource.IsCancellationRequested)
        {
            throw new TimeoutException(
                failureMessage);
        }
    }

    private static bool IsExpectedSqlCancellation(
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        if (exception is OperationCanceledException)
        {
            return true;
        }

        if (exception is SqlException sqlException)
        {
            foreach (SqlError error in sqlException.Errors)
            {
                if (error.Number == -2)
                {
                    return false;
                }
            }

            return sqlException.Message.Contains(
                "Operation cancelled by user",
                StringComparison.OrdinalIgnoreCase)
                ||
                sqlException.Message.Contains(
                    "Operation canceled by user",
                    StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static async Task
        AssertRealSqlCancellationAsync(
            Task operation,
            CancellationToken cancellationToken)
    {
        var exception =
            await Record.ExceptionAsync(() =>
                operation.WaitAsync(
                    TimeSpan.FromSeconds(90)));

        Assert.NotNull(exception);

        Assert.True(
            cancellationToken.IsCancellationRequested);

        Assert.True(
            IsExpectedSqlCancellation(
                exception!,
                cancellationToken),
            $"Expected SQL command cancellation, " +
            $"but received {exception?.GetType().FullName}: " +
            $"{exception?.Message}");

        Assert.False(
            exception!.Data.Contains(
                "BackupCleanupFailed"));
    }

    private static async Task
    RunDirectSqlCancellationAsync(
        bool verifyConnectionReuse)
    {
        await using var context =
            new FailureTestContext();

        await using var executionConnection =
            await context.ConnectionFactory.OpenAsync();

        await using var observer =
            await context.ConnectionFactory.OpenAsync();

        using var identityTimeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(15));

        var identity =
            await ReadSqlRequestIdentityAsync(
                observer,
                executionConnection.ServerProcessId,
                identityTimeout.Token);

        Assert.NotEqual(
            executionConnection.ServerProcessId,
            observer.ServerProcessId);

        using var cancellation =
            new CancellationTokenSource();

        await using var command =
            executionConnection.CreateCommand();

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
            await WaitForSqlConditionAsync(
                token => IsSqlWaitRequestActiveAsync(
                    observer,
                    identity,
                    token),
                TimeSpan.FromSeconds(20),
                "The SQL WAITFOR request was not observed.");

            Assert.False(operation.IsCompleted);

            cancellation.Cancel();

            await AssertRealSqlCancellationAsync(
                operation,
                cancellation.Token);

            await WaitForSqlConditionAsync(
                async token =>
                    !await HasActiveSqlRequestAsync(
                        observer,
                        identity,
                        token),
                TimeSpan.FromSeconds(20),
                "The cancelled SQL request remained active.");

            if (verifyConnectionReuse)
            {
                await using var healthCommand =
                    executionConnection.CreateCommand();

                healthCommand.CommandTimeout = 10;

                healthCommand.CommandText = "SELECT 1;";

                using var healthTimeout =
                    new CancellationTokenSource(
                        TimeSpan.FromSeconds(15));

                var result =
                    await healthCommand.ExecuteScalarAsync(
                        healthTimeout.Token);

                Assert.Equal(
                    1,
                    Assert.IsType<int>(result));
            }

            Assert.False(
                File.Exists(context.BackupPath));
        }
        finally
        {
            cancellation.Cancel();

            try
            {
                await operation.WaitAsync(
                    TimeSpan.FromSeconds(90));
            }
            catch (Exception exception)
                when (IsExpectedSqlCancellation(
                    exception,
                    cancellation.Token))
            {
            }
        }
    }

    [Fact]
    public async Task
    SQL94_ProductionExecutor_CancelsActiveSqlCommand()
    {
        await RunDirectSqlCancellationAsync(
            verifyConnectionReuse: false);
    }

    [Fact]
    public async Task
    SQL95_SqlConnection_IsUsableAfterCancellation()
    {
        await RunDirectSqlCancellationAsync(
            verifyConnectionReuse: true);
    }

    private static async Task
    RunServiceSqlCancellationAsync(
        FailureTestContext context,
        bool writePartialFile)
    {
        await using var observer =
            await context.ConnectionFactory.OpenAsync();

        using var cancellation =
            new CancellationTokenSource();

        var executionIdentity =
            new TaskCompletionSource<SqlRequestIdentity>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        var productionExecutor =
            new SqlBackupCommandExecutor();

        var executor =
            new DelegateCommandExecutor(
                async (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    if (writePartialFile)
                    {
                        await File.WriteAllBytesAsync(
                            context.BackupPath,
                            SampleContent,
                            token);
                    }

                    var connection =
                        command.Connection
                        ?? throw new InvalidOperationException(
                            "The SQL command has no connection.");

                    var identity =
                        await ReadSqlRequestIdentityAsync(
                            observer,
                            connection.ServerProcessId,
                            token);

                    command.Parameters.Clear();

                    command.CommandTimeout = 120;

                    command.CommandText = """
                    WAITFOR DELAY '00:01:00';
                    """;

                    executionIdentity.TrySetResult(
                        identity);

                    await productionExecutor.ExecuteAsync(
                        command,
                        token);
                });

        var service =
            context.CreateService(executor);

        var operation =
            service.CreateFullBackupAsync(
                context.BackupPath,
                cancellation.Token);
        try
        {
            var identity =
                await executionIdentity.Task.WaitAsync(
                    TimeSpan.FromSeconds(30));

            await WaitForSqlConditionAsync(
                token => IsSqlWaitRequestActiveAsync(
                    observer,
                    identity,
                    token),
                TimeSpan.FromSeconds(20),
                "The backup service SQL request " +
                "was not observed.");

            Assert.False(operation.IsCompleted);

            Assert.True(
                File.Exists(context.BackupPath));

            if (writePartialFile)
            {
                Assert.Equal(
                    SampleContent,
                    await File.ReadAllBytesAsync(
                        context.BackupPath));
            }
            else
            {
                Assert.Equal(
                    0L,
                    new FileInfo(
                        context.BackupPath).Length);
            }

            cancellation.Cancel();

            await AssertRealSqlCancellationAsync(
                operation,
                cancellation.Token);

            await WaitForSqlConditionAsync(
                async token =>
                    !await HasActiveSqlRequestAsync(
                        observer,
                        identity,
                        token),
                TimeSpan.FromSeconds(20),
                "The backup service SQL request " +
                "remained active after cancellation.");

            Assert.False(
                File.Exists(context.BackupPath));
        }
        finally
        {
            cancellation.Cancel();

            try
            {
                await operation.WaitAsync(
                    TimeSpan.FromSeconds(90));
            }
            catch (Exception exception)
                when (IsExpectedSqlCancellation(
                    exception,
                    cancellation.Token))
            {
            }
        }
    }

    [Fact]
    public async Task
    SQL96_RealSqlCancellation_RemovesReservedFile()
    {
        await using var context =
            new FailureTestContext();

        await RunServiceSqlCancellationAsync(
            context,
            writePartialFile: false);

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL97_RealSqlCancellation_RemovesPartialFile()
    {
        await using var context =
            new FailureTestContext();

        await RunServiceSqlCancellationAsync(
            context,
            writePartialFile: true);

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL98_NativeBackup_SucceedsAfterRealSqlCancellation()
    {
        await using var context =
            new FailureTestContext();

        await RunServiceSqlCancellationAsync(
            context,
            writePartialFile: true);

        Assert.False(
            File.Exists(context.BackupPath));

        var nativeService =
            context.CreateNativeService();

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromMinutes(3));
        await nativeService.CreateFullBackupAsync(
            context.BackupPath,
            timeout.Token);

        Assert.True(
            File.Exists(context.BackupPath));

        Assert.True(
            new FileInfo(
                context.BackupPath).Length > 0);

        await nativeService.VerifyAsync(
            context.BackupPath,
            timeout.Token);

        var metadata =
            await nativeService.ReadMetadataAsync(
                context.BackupPath,
                timeout.Token);

        Assert.Equal(
            TestDatabase,
            metadata.DatabaseName);

        Assert.Equal(
            1,
            metadata.BackupType);

        Assert.Equal(
            1,
            metadata.Position);

        Assert.True(
            metadata.HasBackupChecksums);

        Assert.True(
            metadata.IsCopyOnly);

        Assert.False(
            metadata.IsDamaged);

        Assert.True(
            metadata.BackupSizeBytes > 0);
    }

    [Fact]
    public async Task
    SQL111_CapturesIdentityBeforeReservation()
    {
        await using var context =
            new FailureTestContext();

        var guard =
            new RecordingTerminationGuard(context);

        guard.BeforeCapture = connection =>
        {
            Assert.Equal(
                ConnectionState.Open,
                connection.State);

            Assert.False(
                File.Exists(context.BackupPath));

            var settings =
                new SqlConnectionStringBuilder(
                    connection.ConnectionString);

            Assert.False(settings.Pooling);

            Assert.Equal(0, settings.ConnectRetryCount);

            Assert.False(
                settings.MultipleActiveResultSets);
        };

        var executor = new DelegateCommandExecutor(
            async (command, token) =>
            {
                Assert.Equal(1, guard.CaptureCalls);

                Assert.NotNull(guard.Identity);

                AssertReservedFile(
                    command,
                    context.BackupPath);

                await File.WriteAllBytesAsync(
                    context.BackupPath,
                    SampleContent,
                    token);
            });

        var service =
            context.CreateService(executor, guard);

        await service.CreateFullBackupAsync(
            context.BackupPath);

        Assert.Equal(1, guard.CaptureCalls);

        Assert.Equal(0, guard.ConfirmationCalls);

        Assert.Equal(
            SampleContent,
            await File.ReadAllBytesAsync(
                context.BackupPath));
    }

    [Fact]
    public async Task
    SQL112_CaptureFailure_CreatesNoFile()
    {
        await using var context =
            new FailureTestContext();

        var expected =
            new InvalidOperationException(
                "Injected identity capture failure.");

        var executionReached = false;

        var guard =
            new RecordingTerminationGuard(context)
            {
                BeforeCapture = _ => throw expected
            };

        var executor =
            new DelegateCommandExecutor(
                (command, token) =>
                {
                    executionReached = true;

                    return Task.CompletedTask;
                });

        var service =
            context.CreateService(executor, guard);

        var actual =
            await Assert.ThrowsAsync<
                InvalidOperationException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath));

        Assert.Same(expected, actual);

        Assert.False(executionReached);

        Assert.False(
            File.Exists(context.BackupPath));

        Assert.Equal(1, guard.CaptureCalls);

        Assert.Equal(0, guard.ConfirmationCalls);
    }

    [Fact]
    public async Task
    SQL113_CancellationAfterCapture_CreatesNoFile()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var executionReached = false;

        var guard =
            new RecordingTerminationGuard(context)
            {
                AfterCapture = () =>
                    cancellation.Cancel()
            };

        var executor =
            new DelegateCommandExecutor(
                (command, token) =>
                {
                    executionReached = true;

                    return Task.CompletedTask;
                });

        var service =
            context.CreateService(executor, guard);

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(() =>
                service.CreateFullBackupAsync(
                    context.BackupPath,
                    cancellation.Token));

        Assert.NotNull(guard.Identity);

        Assert.False(executionReached);

        Assert.False(
            File.Exists(context.BackupPath));

        Assert.Equal(0, guard.ConfirmationCalls);
    }

    [Fact]
    public async Task
    SQL114_TerminationConfirmed_BeforeCleanup()
    {
        await using var context =
            new FailureTestContext();

        var expected =
            new InvalidOperationException(
                "Injected execution failure.");

        var guard =
            new RecordingTerminationGuard(context);

        guard.ConfirmationOverride =
            async identity =>
            {
                Assert.Equal(
                    guard.Identity,
                    identity);

                Assert.NotNull(
                    guard.ExecutionConnection);

                Assert.Equal(
                    ConnectionState.Closed,
                    guard.ExecutionConnection!.State);

                Assert.True(
                    File.Exists(context.BackupPath));

                Assert.Equal(
                    SampleContent,
                    await File.ReadAllBytesAsync(
                        context.BackupPath));

                return new SqlBackupTerminationResult(
                    SqlBackupTerminationStatus.Confirmed,
                    "Injected termination confirmation.");
            };

        var executor =
            new DelegateCommandExecutor(
                async (command, token) =>
                {
                    await File.WriteAllBytesAsync(
                        context.BackupPath,
                        SampleContent,
                        token);

                    throw expected;
                });

        var service =
            context.CreateService(executor, guard);

        var actual =
            await Assert.ThrowsAsync<
                InvalidOperationException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath));

        Assert.Same(expected, actual);

        Assert.Equal(1, guard.ConfirmationCalls);

        Assert.False(
            actual.Data.Contains(
                "BackupCleanupFailed"));

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL115_Cancellation_DoesNotSkipTerminationGuard()
    {
        await using var context =
            new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var guard =
            new RecordingTerminationGuard(context);

        guard.ConfirmationOverride = identity =>
        {
            Assert.True(
                cancellation.IsCancellationRequested);

            Assert.Equal(
                ConnectionState.Closed,
                guard.ExecutionConnection!.State);

            Assert.True(
                File.Exists(context.BackupPath));

            return Task.FromResult(
                new SqlBackupTerminationResult(
                    SqlBackupTerminationStatus.Confirmed,
                    "Injected termination confirmation."));
        };

        var executor =
            new DelegateCommandExecutor(
                async (command, token) =>
                {
                    await File.WriteAllBytesAsync(
                        context.BackupPath,
                        SampleContent,
                        token);

                    cancellation.Cancel();

                    token.ThrowIfCancellationRequested();
                });

        var service =
            context.CreateService(executor, guard);

        var exception =
            await Assert.ThrowsAnyAsync<
                OperationCanceledException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath,
                        cancellation.Token));

        Assert.Equal(1, guard.ConfirmationCalls);

        Assert.False(
            exception.Data.Contains(
                "BackupCleanupFailed"));

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Theory]
    [InlineData("TimedOut")]
    [InlineData("MonitoringFailed")]
    [InlineData("ServerIdentityChanged")]
    public async Task
    SQL116_118_UnconfirmedTermination_DefersCleanup(
        string statusName)
    {
        await using var context =
            new FailureTestContext();

        var status =
            Enum.Parse<SqlBackupTerminationStatus>(
                statusName);

        var expected =
            new InvalidOperationException(
                "Injected SQL execution failure.");

        var guard =
            new RecordingTerminationGuard(context)
            {
                ConfirmationOverride = identity =>
                    Task.FromResult(
                        new SqlBackupTerminationResult(
                            status,
                            "Injected termination failure."))
            };

        var executor =
            new DelegateCommandExecutor(
                async (command, token) =>
                {
                    await File.WriteAllBytesAsync(
                        context.BackupPath,
                        SampleContent,
                        token);

                    throw expected;
                });

        var service =
            context.CreateService(executor, guard);

        var actual =
            await Assert.ThrowsAsync<
                InvalidOperationException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath));

        Assert.Same(expected, actual);

        Assert.Equal(1, guard.ConfirmationCalls);

        Assert.True(
            Assert.IsType<bool>(
                actual.Data["BackupCleanupDeferred"]));

        Assert.True(
            Assert.IsType<bool>(
                actual.Data["BackupCleanupFailed"]));

        Assert.Equal(
            statusName,
            actual.Data["BackupTerminationStatus"]);

        Assert.Equal(
            context.BackupPath,
            actual.Data["BackupCleanupPath"]);

        Assert.True(
            File.Exists(context.BackupPath));

        Assert.Equal(
            SampleContent,
            await File.ReadAllBytesAsync(
                context.BackupPath));
    }

    [Fact]
    public async Task
    SQL119_GuardException_DefersCleanup()
    {
        await using var context =
            new FailureTestContext();

        var executionException =
            new InvalidOperationException(
                "Original execution failure.");

        var verificationException =
            new IOException(
                "Injected termination guard failure.");

        var guard =
            new RecordingTerminationGuard(context)
            {
                ConfirmationOverride = identity =>
                    throw verificationException
            };

        var executor =
            new DelegateCommandExecutor(
                async (command, token) =>
                {
                    await File.WriteAllBytesAsync(
                        context.BackupPath,
                        SampleContent,
                        token);

                    throw executionException;
                });

        var service =
            context.CreateService(executor, guard);

        var actual =
            await Assert.ThrowsAsync<
                InvalidOperationException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath));

        Assert.Same(executionException, actual);

        Assert.Same(
            verificationException,
            actual.Data["BackupTerminationException"]);

        Assert.True(
            Assert.IsType<bool>(
                actual.Data["BackupCleanupDeferred"]));

        Assert.Equal(
            "GuardException",
            actual.Data["BackupTerminationStatus"]);

        Assert.Equal(1, guard.ConfirmationCalls);

        Assert.True(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL120_OperationLock_HeldDuringVerification()
    {
        await using var context =
            new FailureTestContext();

        var expected =
            new InvalidOperationException(
                "Injected backup failure.");

        var guard =
            new RecordingTerminationGuard(context);

        guard.ConfirmationOverride =
            async identity =>
            {
                var operationLock =
                    new SqlBackupOperationLock();

                using var cancellation =
                    new CancellationTokenSource();

                var waitingOperation =
                    operationLock.AcquireAsync(
                        cancellation.Token);

                if (waitingOperation.IsCompleted)
                {
                    using var unexpectedLock =
                        await waitingOperation;

                    throw new InvalidOperationException(
                        "The backup operation lock " +
                        "was released prematurely.");
                }

                cancellation.Cancel();

                await Assert.ThrowsAnyAsync<
                    OperationCanceledException>(
                        async () =>
                        {
                            using var acquiredLock =
                                await waitingOperation;
                        });

                Assert.True(
                    File.Exists(context.BackupPath));

                return new SqlBackupTerminationResult(
                    SqlBackupTerminationStatus.Confirmed,
                    "Injected termination confirmation.");
            };

        var executor =
            new DelegateCommandExecutor(
                (command, token) => throw expected);

        var service =
            context.CreateService(executor, guard);

        var actual =
            await Assert.ThrowsAsync<
                InvalidOperationException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath));

        Assert.Same(expected, actual);

        Assert.Equal(1, guard.ConfirmationCalls);

        Assert.False(
            actual.Data.Contains(
                "BackupCleanupFailed"));

        Assert.False(
            File.Exists(context.BackupPath));

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(5));

        using var releasedLock =
            await new SqlBackupOperationLock()
                .AcquireAsync(timeout.Token);
    }

    [Fact]
    public async Task
    SQL121_EmptyOutput_RequiresTerminationConfirmation()
    {
        await using var context =
            new FailureTestContext();

        var guard =
            new RecordingTerminationGuard(context);

        guard.ConfirmationOverride = identity =>
        {
            Assert.True(
                File.Exists(context.BackupPath));

            Assert.Equal(
                0L,
                new FileInfo(
                    context.BackupPath).Length);

            return Task.FromResult(
                new SqlBackupTerminationResult(
                    SqlBackupTerminationStatus.Confirmed,
                    "Injected termination confirmation."));
        };

        var executor =
            new DelegateCommandExecutor(
                (command, token) =>
                    Task.CompletedTask);

        var service =
            context.CreateService(executor, guard);

        var exception =
            await Assert.ThrowsAsync<
                InvalidDataException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath));

        Assert.Equal(1, guard.ConfirmationCalls);

        Assert.False(
            exception.Data.Contains(
                "BackupCleanupFailed"));

        Assert.False(
            File.Exists(context.BackupPath));
    }

    [Fact]
    public async Task
    SQL122_ExistingFile_SkipsTerminationGuard()
    {
        await using var context =
            new FailureTestContext();

        await File.WriteAllBytesAsync(
            context.BackupPath,
            SampleContent);

        var executionReached = false;

        var guard =
            new RecordingTerminationGuard(context);

        var executor =
            new DelegateCommandExecutor(
                (command, token) =>
                {
                    executionReached = true;

                    return Task.CompletedTask;
                });

        var service =
            context.CreateService(executor, guard);

        await Assert.ThrowsAsync<IOException>(() =>
            service.CreateFullBackupAsync(
                context.BackupPath));

        Assert.False(executionReached);

        Assert.Equal(0, guard.CaptureCalls);

        Assert.Equal(0, guard.ConfirmationCalls);

        Assert.Equal(
            SampleContent,
            await File.ReadAllBytesAsync(
                context.BackupPath));
    }


    [Fact]
    public async Task
        SQL124_OriginalException_PreservedWhenFileCleanupFails()
    {
        await using var context = new FailureTestContext();

        var original = new InvalidOperationException(
            "C7.4 injected original execution failure.");

        FileStream? fileLock = null;

        try
        {
            var executor = new DelegateCommandExecutor(
                (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    fileLock = new FileStream(
                        context.BackupPath,
                        FileMode.Open,
                        FileAccess.ReadWrite,
                        FileShare.None);

                    throw original;
                });

            var service = context.CreateService(executor);

            var actual = await Assert.ThrowsAsync<
                InvalidOperationException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath));

            Assert.Same(original, actual);

            Assert.Equal(
                "C7.4 injected original execution failure.",
                actual.Message);

            Assert.True(
                actual.Data.Contains("BackupCleanupFailed"),
                "Cleanup failure was not recorded.");

            Assert.Equal(
                true,
                actual.Data["BackupCleanupFailed"]);

            Assert.IsAssignableFrom<Exception>(
                actual.Data["BackupCleanupException"]);

            Assert.Equal(
                context.BackupPath,
                actual.Data["BackupCleanupPath"]);

            Assert.True(
                File.Exists(context.BackupPath));
        }
        finally
        {
            fileLock?.Dispose();
        }
    }


    [Fact]
    public async Task
        SQL125_CancellationException_PreservedWhenCleanupFails()
    {
        await using var context = new FailureTestContext();

        using var cancellation =
            new CancellationTokenSource();

        var original = new OperationCanceledException(
            "C7.4 injected cancellation.",
            cancellation.Token);

        FileStream? fileLock = null;

        try
        {
            var executor = new DelegateCommandExecutor(
                (command, token) =>
                {
                    AssertReservedFile(
                        command,
                        context.BackupPath);

                    fileLock = new FileStream(
                        context.BackupPath,
                        FileMode.Open,
                        FileAccess.ReadWrite,
                        FileShare.None);

                    throw original;
                });

            var service = context.CreateService(executor);

            var actual = await Assert.ThrowsAsync<
                OperationCanceledException>(() =>
                    service.CreateFullBackupAsync(
                        context.BackupPath,
                        cancellation.Token));

            Assert.Same(original, actual);

            Assert.Equal(
                "C7.4 injected cancellation.",
                actual.Message);

            Assert.True(
                actual.Data.Contains("BackupCleanupFailed"),
                "Secondary cleanup failure was not recorded.");

            Assert.Equal(
                true,
                actual.Data["BackupCleanupFailed"]);

            Assert.IsAssignableFrom<Exception>(
                actual.Data["BackupCleanupException"]);

            Assert.Equal(
                context.BackupPath,
                actual.Data["BackupCleanupPath"]);

            Assert.True(
                File.Exists(context.BackupPath));
        }
        finally
        {
            fileLock?.Dispose();
        }
    }


    private sealed class RecordingTerminationGuard
    : ISqlBackupTerminationGuard
    {
        private readonly FailureTestContext _context;

        private readonly SqlBackupTerminationGuard _inner;

        public int CaptureCalls { get; private set; }

        public int ConfirmationCalls { get; private set; }

        public SqlConnection? ExecutionConnection
        {
            get;
            private set;
        }

        public SqlBackupExecutionIdentity? Identity
        {
            get;
            private set;
        }

        public Action<SqlConnection>? BeforeCapture
        {
            get;
            set;
        }

        public Action? AfterCapture
        {
            get;
            set;
        }

        public Func<
            SqlBackupExecutionIdentity,
            Task<SqlBackupTerminationResult>>?
            ConfirmationOverride
        {
            get;
            set;
        }

        public RecordingTerminationGuard(
            FailureTestContext context)
        {
            _context = context;

            _inner = new SqlBackupTerminationGuard(
                context.ConnectionFactory,
                context.Options);
        }

        public async Task<SqlBackupExecutionIdentity>
            CaptureAsync(
                SqlConnection executionConnection,
                CancellationToken cancellationToken = default)
        {
            CaptureCalls++;

            ExecutionConnection = executionConnection;

            BeforeCapture?.Invoke(executionConnection);

            var identity =
                await _inner.CaptureAsync(
                    executionConnection,
                    cancellationToken);

            Identity = identity;

            _context.ExecutionIdentities.Add(identity);

            AfterCapture?.Invoke();

            return identity;
        }

        public Task<SqlBackupTerminationResult>
            ConfirmTerminationAsync(
                SqlBackupExecutionIdentity identity)
        {
            ConfirmationCalls++;

            if (ConfirmationOverride is not null)
            {
                return ConfirmationOverride(identity);
            }

            return _inner.ConfirmTerminationAsync(identity);
        }
    }
}
