
using System;
using System.IO;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupProductionRecoveryTests
{
    private sealed class Context : IDisposable
    {
        public string Root { get; }
        public string Recovery { get; }
        public string Staging { get; }

        public Context()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage-C76B63-" +
                Guid.NewGuid().ToString("N"));

            Recovery = Path.Combine(Root, "Recovery");
            Staging = Path.Combine(Root, "SqlStaging");

            Directory.CreateDirectory(Recovery);
            Directory.CreateDirectory(Staging);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    [Fact]
    public void SQL175_EmptyValidStorage_Initializes()
    {
        using var context = new Context();

        var dependencies =
            SqlBackupProductionRecovery.CreateForDirectories(
                context.Recovery,
                context.Staging);

        Assert.NotNull(dependencies.Journal);
        Assert.NotNull(dependencies.Gate);

        dependencies.Gate.RequireSafeToStart();
    }

    [Fact]
    public void SQL176_PendingJournal_BlocksInitialization()
    {
        using var context = new Context();

        var journal = new SqlBackupRecoveryJournal(
            context.Recovery);

        journal.Begin(
            "AutoGarage_BackupTests",
            Guid.NewGuid().ToString("N") + ".bak");

        Assert.Throws<InvalidOperationException>(() =>
            SqlBackupProductionRecovery.CreateForDirectories(
                context.Recovery,
                context.Staging));
    }

    [Fact]
    public void SQL177_MissingRecoveryDirectory_FailsClosed()
    {
        using var context = new Context();

        Directory.Delete(context.Recovery);

        Assert.ThrowsAny<IOException>(() =>
            SqlBackupProductionRecovery.CreateForDirectories(
                context.Recovery,
                context.Staging));

        Assert.False(Directory.Exists(context.Recovery));
    }

    [Fact]
    public void SQL178_UnexpectedStagingFile_BlocksInitialization()
    {
        using var context = new Context();

        var unexpected = Path.Combine(
            context.Staging,
            "unexpected.tmp");

        File.WriteAllText(unexpected, "preserve");

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupProductionRecovery.CreateForDirectories(
                context.Recovery,
                context.Staging));

        Assert.Equal(
            "preserve",
            File.ReadAllText(unexpected));
    }
}
