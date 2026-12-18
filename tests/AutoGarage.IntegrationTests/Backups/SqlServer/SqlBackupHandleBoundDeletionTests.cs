
using System;
using System.ComponentModel;
using System.IO;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupHandleBoundDeletionTests
{
    private sealed class TestContext : IDisposable
    {
        public string Root { get; }
        public string StagingDirectory { get; }
        public string RecoveryDirectory { get; }

        public SqlBackupSecureFileInspector Inspector { get; }
        public SqlBackupHandleBoundDeletion Deletion { get; }
        public SqlBackupRecoveryJournal Journal { get; }
        public SqlBackupRecoveryGate Gate { get; }

        public TestContext()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage-DeletionTests-" +
                Guid.NewGuid().ToString("N"));

            StagingDirectory = Path.Combine(
                Root, "SqlStaging");

            RecoveryDirectory = Path.Combine(
                Root, "Recovery");

            Directory.CreateDirectory(StagingDirectory);
            Directory.CreateDirectory(RecoveryDirectory);

            Inspector = new SqlBackupSecureFileInspector(
                StagingDirectory);

            Deletion = new SqlBackupHandleBoundDeletion(
                StagingDirectory);

            Journal = new SqlBackupRecoveryJournal(
                RecoveryDirectory);

            Gate = new SqlBackupRecoveryGate(
                Journal,
                new SqlStagingRecoveryInspector(
                    StagingDirectory));
        }

        public string CreateBackup()
        {
            var path = Path.Combine(
                StagingDirectory,
                Guid.NewGuid().ToString("N") + ".bak");

            File.WriteAllBytes(
                path,
                new byte[] { 10, 20, 30, 40 });

            return path;
        }

        public void Dispose()
        {
            // Only remove this test's uniquely created directory.
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }

    [Fact]
    public void ValidIdentity_DeletesOnlyExpectedFile()
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var context = new TestContext();

        var target = context.CreateBackup();
        var other = context.CreateBackup();

        var identity = context.Inspector.Inspect(target);

        context.Deletion.DeleteVerified(
            target, identity);

        Assert.False(File.Exists(target));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public void IdentityMismatch_PreservesFile()
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var context = new TestContext();

        var target = context.CreateBackup();
        var other = context.CreateBackup();

        var wrongIdentity = context.Inspector.Inspect(other);

        Assert.Throws<InvalidOperationException>(() =>
            context.Deletion.DeleteVerified(
                target, wrongIdentity));

        Assert.True(File.Exists(target));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public void SharingViolation_PreservesFile()
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var context = new TestContext();

        var target = context.CreateBackup();
        var identity = context.Inspector.Inspect(target);

        using (var blocker = new FileStream(
            target,
            FileMode.Open,
            FileAccess.Read,
            FileShare.None))
        {
            var exception = Assert.Throws<IOException>(() =>
                context.Deletion.DeleteVerified(
                    target, identity));

            Assert.Equal(32, exception.HResult & 0xFFFF);

            Assert.True(File.Exists(target));
        }

        Assert.True(File.Exists(target));
    }

    [Fact]
    public void FinalizingJournal_BlocksNextBackup()
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var context = new TestContext();

        var target = context.CreateBackup();

        var operationId = context.Journal.Begin(
            "AutoGarage_BackupTests",
            Path.GetFileName(target));

        context.Journal.MarkCompleted(operationId);
        context.Journal.MarkFinalizing(operationId);

        Assert.Throws<InvalidOperationException>(
            context.Gate.RequireSafeToStart);

        Assert.True(File.Exists(target));
    }


    [Fact]
    public void FinalizingWithoutPlaintext_BlocksRestart()
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var context = new TestContext();

        var backupPath = context.CreateBackup();

        var operationId = context.Journal.Begin(
            "AutoGarage_BackupTests",
            Path.GetFileName(backupPath));

        context.Journal.MarkCompleted(operationId);
        context.Journal.MarkFinalizing(operationId);

        var identity = context.Inspector.Inspect(backupPath);

        context.Deletion.DeleteVerified(
            backupPath, identity);

        Assert.False(File.Exists(backupPath));

        var restartedGate = new SqlBackupRecoveryGate(
            new SqlBackupRecoveryJournal(
                context.RecoveryDirectory),
            new SqlStagingRecoveryInspector(
                context.StagingDirectory));

        Assert.Throws<InvalidOperationException>(
            restartedGate.RequireSafeToStart);

        Assert.Equal(
            SqlBackupJournalState.Finalizing,
            Assert.Single(context.Journal.Inspect()).State);
    }


    [Fact]
    public void FinalizedWithPlaintext_BlocksRestart()
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var context = new TestContext();

        var backupPath = context.CreateBackup();

        var operationId = context.Journal.Begin(
            "AutoGarage_BackupTests",
            Path.GetFileName(backupPath));

        context.Journal.MarkCompleted(operationId);
        context.Journal.MarkFinalizing(operationId);

        context.Journal.MarkFinalized(operationId);

        Assert.Throws<InvalidOperationException>(
            context.Gate.RequireSafeToStart);

        Assert.True(File.Exists(backupPath));
    }

}
