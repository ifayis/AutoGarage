
using System;
using System.IO;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupRecoveryIdentityTests
{
    private static string NewDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "AutoGarage-C76B3-" +
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(path);
        return path;
    }

    private static SqlBackupExecutionIdentity NewIdentity()
    {
        return new SqlBackupExecutionIdentity(
            SessionId: 72,
            ConnectionId: Guid.NewGuid(),
            SessionLoginTime: new DateTime(
                2026, 12, 16, 10, 0, 0,
                DateTimeKind.Unspecified),
            ServerName: @"LOCALHOST\SQLEXPRESS",
            ServerStartTime: new DateTime(
                2026, 12, 16, 9, 0, 0,
                DateTimeKind.Unspecified));
    }

    [Fact]
    public void SQL150_Identity_PersistsAcrossRestart()
    {
        var directory = NewDirectory();

        try
        {
            var journal =
                new SqlBackupRecoveryJournal(directory);

            var operationId = journal.Begin(
                "AutoGarage_BackupTests",
                Guid.NewGuid().ToString("N") + ".bak");

            var identity = NewIdentity();

            journal.AttachExecutionIdentity(
                operationId, identity);

            var restarted =
                new SqlBackupRecoveryJournal(directory);

            var persisted =
                restarted.ReadExecutionIdentity(operationId);

            Assert.NotNull(persisted);
            Assert.Equal(identity.SessionId, persisted.SessionId);
            Assert.Equal(
                identity.ConnectionId,
                persisted.ConnectionId);
            Assert.Equal(
                identity.SessionLoginTime,
                persisted.SessionLoginTime);
            Assert.Equal(
                identity.ServerName,
                persisted.ServerName);
            Assert.Equal(
                identity.ServerStartTime,
                persisted.ServerStartTime);

            Assert.Throws<InvalidOperationException>(
                restarted.RequireNoUnresolvedOperations);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL151_Identity_CannotBeOverwritten()
    {
        var directory = NewDirectory();

        try
        {
            var journal =
                new SqlBackupRecoveryJournal(directory);

            var operationId = journal.Begin(
                "AutoGarage_BackupTests",
                Guid.NewGuid().ToString("N") + ".bak");

            var original = NewIdentity();

            journal.AttachExecutionIdentity(
                operationId, original);

            Assert.Throws<InvalidOperationException>(() =>
                journal.AttachExecutionIdentity(
                    operationId, NewIdentity()));

            var persisted =
                journal.ReadExecutionIdentity(operationId);

            Assert.Equal(
                original.ConnectionId,
                persisted!.ConnectionId);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL152_PendingWithoutIdentity_FailsClosed()
    {
        var directory = NewDirectory();

        try
        {
            var journal =
                new SqlBackupRecoveryJournal(directory);

            var operationId = journal.Begin(
                "AutoGarage_BackupTests",
                Guid.NewGuid().ToString("N") + ".bak");

            Assert.Null(
                journal.ReadExecutionIdentity(operationId));

            Assert.Throws<InvalidOperationException>(
                journal.RequireNoUnresolvedOperations);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL153_InterruptedIdentityWrite_FailsClosed()
    {
        var directory = NewDirectory();

        try
        {
            var journal =
                new SqlBackupRecoveryJournal(directory);

            var operationId = journal.Begin(
                "AutoGarage_BackupTests",
                Guid.NewGuid().ToString("N") + ".bak");

            var temporary = Path.Combine(
                directory,
                operationId.ToString("N") +
                ".interrupted.writing");

            File.WriteAllText(
                temporary, "incomplete journal update");

            Assert.Throws<InvalidDataException>(
                journal.RequireNoUnresolvedOperations);

            Assert.True(File.Exists(temporary));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void SQL154_CompletedIdentity_RemainsReadable()
    {
        var directory = NewDirectory();

        try
        {
            var journal =
                new SqlBackupRecoveryJournal(directory);

            var operationId = journal.Begin(
                "AutoGarage_BackupTests",
                Guid.NewGuid().ToString("N") + ".bak");

            var identity = NewIdentity();

            journal.AttachExecutionIdentity(
                operationId, identity);

            journal.MarkCompleted(operationId);

            var restarted =
                new SqlBackupRecoveryJournal(directory);

            var persisted =
                restarted.ReadExecutionIdentity(operationId);

            Assert.NotNull(persisted);
            Assert.Equal(
                identity.ConnectionId,
                persisted.ConnectionId);

            restarted.RequireNoUnresolvedOperations();
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
