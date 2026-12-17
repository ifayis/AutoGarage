
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupRecoveryCoordinatorTests
{
    private sealed class Context : IDisposable
    {
        public string Root { get; }
        public string Staging { get; }

        public SqlBackupRecoveryJournal Journal { get; }
        public SqlStagingRecoveryInspector Inspector { get; }

        public string MutexName { get; } =
            @"Global\AutoGarage.C76B5." +
            Guid.NewGuid().ToString("N");

        public Context()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage-C76B5-" +
                Guid.NewGuid().ToString("N"));

            Staging = Path.Combine(Root, "SqlStaging");
            var journalPath = Path.Combine(Root, "Recovery");

            Directory.CreateDirectory(Staging);
            Directory.CreateDirectory(journalPath);

            Journal = new SqlBackupRecoveryJournal(journalPath);
            Inspector = new SqlStagingRecoveryInspector(Staging);
        }

        public (Guid Id, string Path) CreatePending(
            bool withIdentity = true,
            bool withFile = true)
        {
            var name = Guid.NewGuid().ToString("N") + ".bak";
            var path = System.IO.Path.Combine(Staging, name);

            var id = Journal.Begin(
                "AutoGarage_BackupTests", name);

            if (withIdentity)
            {
                Journal.AttachExecutionIdentity(
                    id,
                    new SqlBackupExecutionIdentity(
                        SessionId: 72,
                        ConnectionId: Guid.NewGuid(),
                        SessionLoginTime: new DateTime(
                            2026, 12, 16, 10, 0, 0),
                        ServerName: @"LOCALHOST\SQLEXPRESS",
                        ServerStartTime: new DateTime(
                            2026, 12, 16, 9, 0, 0)));
            }

            if (withFile)
            {
                File.WriteAllBytes(
                    path, new byte[] { 10, 20, 30 });
            }

            return (id, path);
        }

        public SqlBackupRecoveryCoordinator Coordinator(
            SqlBackupTerminationStatus status,
            Func<string, Task>? cleanup = null)
        {
            return new SqlBackupRecoveryCoordinator(
                Journal,
                Inspector,
                identity => Task.FromResult(status),
                cleanup ?? (path =>
                {
                    File.Delete(path);
                    return Task.CompletedTask;
                }),
                MutexName);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    [Fact]
    public async Task SQL158_ConfirmedTermination_ResolvesCleanup()
    {
        using var context = new Context();

        var (id, path) = context.CreatePending();

        await context.Coordinator(
            SqlBackupTerminationStatus.Confirmed)
            .RecoverAsync(id);

        Assert.False(File.Exists(path));

        Assert.Equal(
            SqlBackupJournalState.Resolved,
            Assert.Single(context.Journal.Inspect()).State);
    }

    [Fact]
    public async Task SQL159_UnconfirmedTermination_PreservesFile()
    {
        using var context = new Context();

        var (id, path) = context.CreatePending();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Coordinator(
                SqlBackupTerminationStatus.TimedOut)
                .RecoverAsync(id));

        Assert.True(File.Exists(path));

        Assert.Equal(
            SqlBackupJournalState.Pending,
            Assert.Single(context.Journal.Inspect()).State);
    }

    [Fact]
    public async Task SQL160_MissingIdentity_BlocksRecovery()
    {
        using var context = new Context();

        var (id, path) = context.CreatePending(
            withIdentity: false);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Coordinator(
                SqlBackupTerminationStatus.Confirmed)
                .RecoverAsync(id));

        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task SQL161_UnexpectedStagingFile_BlocksRecovery()
    {
        using var context = new Context();

        var (id, path) = context.CreatePending();

        var unexpected = Path.Combine(
            context.Staging, "unexpected.tmp");

        File.WriteAllText(unexpected, "preserve");

        await Assert.ThrowsAsync<InvalidDataException>(
            () => context.Coordinator(
                SqlBackupTerminationStatus.Confirmed)
                .RecoverAsync(id));

        Assert.True(File.Exists(path));
        Assert.True(File.Exists(unexpected));
    }

    [Fact]
    public async Task SQL162_CleanupFailure_LeavesRecovering()
    {
        using var context = new Context();

        var (id, path) = context.CreatePending();

        var injected = new IOException(
            "Injected cleanup failure.");

        var coordinator = context.Coordinator(
            SqlBackupTerminationStatus.Confirmed,
            cleanup: _ => Task.FromException(injected));

        var actual = await Assert.ThrowsAsync<IOException>(
            () => coordinator.RecoverAsync(id));

        Assert.Same(injected, actual);
        Assert.True(File.Exists(path));

        Assert.Equal(
            SqlBackupJournalState.Recovering,
            Assert.Single(context.Journal.Inspect()).State);
    }

    [Fact]
    public async Task SQL163_ResolvedOperation_CannotRunTwice()
    {
        using var context = new Context();

        var (id, path) = context.CreatePending();

        var coordinator = context.Coordinator(
            SqlBackupTerminationStatus.Confirmed);

        await coordinator.RecoverAsync(id);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => coordinator.RecoverAsync(id));

        Assert.False(File.Exists(path));

        Assert.Equal(
            SqlBackupJournalState.Resolved,
            Assert.Single(context.Journal.Inspect()).State);
    }

    [Fact]
    public async Task SQL164_InterruptedCleanup_FailsClosed()
    {
        using var context = new Context();

        var (id, path) = context.CreatePending();

        context.Journal.MarkRecovering(id);
        File.Delete(path);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Coordinator(
                SqlBackupTerminationStatus.Confirmed)
                .RecoverAsync(id));

        Assert.Equal(
            SqlBackupJournalState.Recovering,
            Assert.Single(context.Journal.Inspect()).State);

        Assert.Throws<InvalidOperationException>(
            context.Journal.RequireNoUnresolvedOperations);
    }
}
