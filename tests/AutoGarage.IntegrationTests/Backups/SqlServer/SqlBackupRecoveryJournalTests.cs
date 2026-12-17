
using System;
using System.IO;
using System.Linq;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupRecoveryJournalTests
{
    private static string CreateTestDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "AutoGarage-C76B-" +
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(path);
        return path;
    }

    private static string NewBackupName() =>
        Guid.NewGuid().ToString("N") + ".bak";

    [Fact]
    public void SQL138_EmptyJournal_AllowsNewOperation()
    {
        var directory = CreateTestDirectory();

        try
        {
            var journal =
                new SqlBackupRecoveryJournal(directory);

            journal.RequireNoUnresolvedOperations();

            Assert.Empty(journal.Inspect());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL139_Begin_CreatesDurablePendingRecord()
    {
        var directory = CreateTestDirectory();

        try
        {
            var journal =
                new SqlBackupRecoveryJournal(directory);

            var backupName = NewBackupName();

            var id = journal.Begin(
                "AutoGarage_BackupTests",
                backupName);

            var record = Assert.Single(journal.Inspect());

            Assert.Equal(id, record.OperationId);
            Assert.Equal(
                SqlBackupJournalState.Pending,
                record.State);
            Assert.Equal(
                "AutoGarage_BackupTests",
                record.DatabaseName);
            Assert.Equal(
                backupName,
                record.BackupFileName);

            Assert.True(File.Exists(
                Path.Combine(
                    directory,
                    id.ToString("N") + ".pending")));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL140_PendingRecord_BlocksAfterRestart()
    {
        var directory = CreateTestDirectory();

        try
        {
            var first =
                new SqlBackupRecoveryJournal(directory);

            first.Begin(
                "AutoGarage_BackupTests",
                NewBackupName());

            // Simulate reconstructing the journal after restart.
            var restarted =
                new SqlBackupRecoveryJournal(directory);

            Assert.Throws<InvalidOperationException>(
                restarted.RequireNoUnresolvedOperations);

            Assert.Throws<InvalidOperationException>(() =>
                restarted.Begin(
                    "AutoGarage_BackupTests",
                    NewBackupName()));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL141_CompletedRecord_DoesNotBlockNewOperation()
    {
        var directory = CreateTestDirectory();

        try
        {
            var journal =
                new SqlBackupRecoveryJournal(directory);

            var firstId = journal.Begin(
                "AutoGarage_BackupTests",
                NewBackupName());

            journal.MarkCompleted(firstId);

            var completed =
                Assert.Single(journal.Inspect());

            Assert.Equal(
                SqlBackupJournalState.Completed,
                completed.State);

            journal.RequireNoUnresolvedOperations();

            var secondId = journal.Begin(
                "AutoGarage_BackupTests",
                NewBackupName());

            Assert.NotEqual(firstId, secondId);

            Assert.Equal(2, journal.Inspect().Count);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL142_CorruptedJournal_FailsClosed()
    {
        var directory = CreateTestDirectory();

        try
        {
            var path = Path.Combine(
                directory,
                Guid.NewGuid().ToString("N") +
                ".pending");

            File.WriteAllText(
                path,
                "{invalid json");

            var journal =
                new SqlBackupRecoveryJournal(directory);

            Assert.Throws<InvalidDataException>(
                journal.RequireNoUnresolvedOperations);

            Assert.True(File.Exists(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL143_UnexpectedJournalEntry_FailsClosed()
    {
        var directory = CreateTestDirectory();

        try
        {
            var path = Path.Combine(
                directory,
                "unexpected.tmp");

            File.WriteAllText(path, "preserve");

            var journal =
                new SqlBackupRecoveryJournal(directory);

            Assert.Throws<InvalidDataException>(
                journal.RequireNoUnresolvedOperations);

            Assert.Equal(
                "preserve",
                File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
