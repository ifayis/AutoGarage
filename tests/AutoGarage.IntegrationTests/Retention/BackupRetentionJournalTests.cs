
using AutoGarage.Infrastructure.Backups.Retention;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Retention;

public sealed class BackupRetentionJournalTests
{
    [Fact]
    public void RollbackTransitions_PreserveOperationIdentity()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var directory = CreateDirectory();
        var journal = new BackupRetentionJournal(directory);
        var backupId = Guid.NewGuid();

        var prepared = journal.Prepare(backupId);

        journal.MarkDeleting(prepared.OperationId);
        journal.MarkRollingBack(prepared.OperationId);
        journal.MarkRolledBack(prepared.OperationId);

        var result = Assert.Single(journal.Inspect());

        Assert.Equal(prepared.OperationId, result.OperationId);
        Assert.Equal(backupId, result.BackupHistoryId);
        Assert.Equal("RolledBack", result.State);

        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void MarkRolledBack_RejectsDeletingState()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var directory = CreateDirectory();
        var journal = new BackupRetentionJournal(directory);

        var operation = journal.Prepare(Guid.NewGuid());

        journal.MarkDeleting(operation.OperationId);

        Assert.Throws<InvalidOperationException>(() =>
            journal.MarkRolledBack(operation.OperationId));

        Assert.Equal(
            "Deleting",
            Assert.Single(journal.Inspect()).State);

        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void MarkRollingBack_RejectsPreparedState()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var directory = CreateDirectory();
        var journal = new BackupRetentionJournal(directory);

        var operation = journal.Prepare(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() =>
            journal.MarkRollingBack(operation.OperationId));

        Assert.Equal(
            "Prepared",
            Assert.Single(journal.Inspect()).State);

        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void Prepare_RejectsExistingOperation()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var directory = CreateDirectory();
        var journal = new BackupRetentionJournal(directory);

        journal.Prepare(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() =>
            journal.Prepare(Guid.NewGuid()));

        Assert.Single(journal.Inspect());

        Directory.Delete(directory, recursive: true);
    }

    private static string CreateDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "AutoGarage-RetentionJournalTests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(path);

        return path;
    }
}
