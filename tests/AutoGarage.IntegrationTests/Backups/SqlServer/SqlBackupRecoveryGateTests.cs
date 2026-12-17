
using System;
using System.IO;
using System.Threading.Tasks;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupRecoveryGateTests
{
    private sealed class TestContext : IDisposable
    {
        public string Root { get; }
        public string JournalDirectory { get; }
        public string StagingDirectory { get; }

        public SqlBackupRecoveryJournal Journal { get; }
        public SqlBackupRecoveryGate Gate { get; }

        public TestContext()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage-C76B2-" +
                Guid.NewGuid().ToString("N"));

            JournalDirectory =
                Path.Combine(Root, "Recovery");

            StagingDirectory =
                Path.Combine(Root, "SqlStaging");

            Directory.CreateDirectory(JournalDirectory);
            Directory.CreateDirectory(StagingDirectory);

            Journal = new SqlBackupRecoveryJournal(
                JournalDirectory);

            Gate = new SqlBackupRecoveryGate(
                Journal,
                new SqlStagingRecoveryInspector(
                    StagingDirectory));
        }

        public string NewBackupPath()
        {
            return Path.Combine(
                StagingDirectory,
                Guid.NewGuid().ToString("N") + ".bak");
        }

        public void Dispose()
        {
            // Test-only, uniquely generated directory.
            // No SQL process uses these synthetic files.
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    [Fact]
    public void SQL144_EmptyJournalAndStaging_AllowsOperation()
    {
        using var context = new TestContext();

        context.Gate.RequireSafeToStart();
    }

    [Fact]
    public void SQL145_PendingJournal_BlocksAfterRestart()
    {
        using var context = new TestContext();

        var backupPath = context.NewBackupPath();

        context.Journal.Begin(
            "AutoGarage_BackupTests",
            Path.GetFileName(backupPath));

        // Construct a new gate to simulate a restart.
        var restarted = new SqlBackupRecoveryGate(
            new SqlBackupRecoveryJournal(
                context.JournalDirectory),
            new SqlStagingRecoveryInspector(
                context.StagingDirectory));

        Assert.Throws<InvalidOperationException>(
            restarted.RequireSafeToStart);
    }

    [Fact]
    public async Task SQL146_UnownedPlaintextBackup_IsBlocked()
    {
        using var context = new TestContext();

        var backupPath = context.NewBackupPath();

        var original = new byte[] { 10, 20, 30, 40 };

        await File.WriteAllBytesAsync(
            backupPath,
            original);

        Assert.Throws<InvalidOperationException>(
            context.Gate.RequireSafeToStart);

        Assert.Equal(
            original,
            await File.ReadAllBytesAsync(backupPath));
    }

    [Fact]
    public async Task SQL147_CompletedOwnedBackup_IsRecognized()
    {
        using var context = new TestContext();

        var backupPath = context.NewBackupPath();

        var id = context.Journal.Begin(
            "AutoGarage_BackupTests",
            Path.GetFileName(backupPath));

        await File.WriteAllBytesAsync(
            backupPath,
            new byte[] { 1, 2, 3 });

        context.Journal.MarkCompleted(id);

        context.Gate.RequireSafeToStart();

        Assert.True(File.Exists(backupPath));
    }

    [Fact]
    public void SQL148_CompletedRecordWithoutFile_IsBlocked()
    {
        using var context = new TestContext();

        var backupPath = context.NewBackupPath();

        var id = context.Journal.Begin(
            "AutoGarage_BackupTests",
            Path.GetFileName(backupPath));

        context.Journal.MarkCompleted(id);

        Assert.Throws<InvalidOperationException>(
            context.Gate.RequireSafeToStart);
    }

    [Fact]
    public async Task SQL149_UnexpectedStagingEntry_IsPreserved()
    {
        using var context = new TestContext();

        var unexpected = Path.Combine(
            context.StagingDirectory,
            "unexpected.tmp");

        await File.WriteAllTextAsync(
            unexpected,
            "preserve");

        Assert.Throws<InvalidDataException>(
            context.Gate.RequireSafeToStart);

        Assert.Equal(
            "preserve",
            await File.ReadAllTextAsync(unexpected));
    }
}
