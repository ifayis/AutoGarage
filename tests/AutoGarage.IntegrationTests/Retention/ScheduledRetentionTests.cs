using System.Security.Cryptography;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Retention;
using AutoGarage.Infrastructure.Backups.Scheduling;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Retention;

public sealed class ScheduledRetentionTests
{
    [Fact]
    public void NoImplicitActivation()
    {
        var options = new BackupSchedulerOptions();
        Assert.Equal("Off", options.RetentionMode);
        Assert.Empty(options.RetentionDatabase);
    }

    [Fact]
    public void OmanMidnightStartsNextMonth()
    {
        var cutoff = new DateTime(2026,12,31,20,0,0,DateTimeKind.Utc);
        Assert.Equal(cutoff, ScheduledRetention.OmanMonthStartUtc(cutoff));
        Assert.Equal(cutoff.AddMonths(-1), ScheduledRetention.OmanMonthStartUtc(cutoff.AddTicks(-1)));
    }

    [Fact]
    public void OnlyOlderVerifiedAutomaticRowsQualify()
    {
        var now = DateTime.UtcNow;
        var id = Guid.NewGuid();
        var fresh = new BackupHistory { BackupHistoryId = Guid.NewGuid(), BackupCompletedAt = now };
        BackupHistory Example() => new()
        {
            BackupHistoryId = id, BackupFileName = $"{id:N}.agbackup",
            BackupType = "Automatic", DatabaseName = "Test", Status = "Completed",
            BackupCompletedAt = now.AddDays(-50), IsProtected = false,
            IncludesDatabase = true, IsEncrypted = true, IsVerified = true,
            IsSuccessful = true, FileSizeBytes = 1024, Sha256Checksum = new string('A',64)
        };
        bool Allows(BackupHistory row) => ScheduledRetention.CanRotate(row, fresh, "Test", now);
        Assert.True(Allows(Example()));
        foreach (var change in new Action<BackupHistory>[] {
            x => x.IsProtected = true, x => x.IsDeleted = true, x => x.IsVerified = false,
            x => x.BackupType = "Manual", x => x.BackupType = "PreRestore",
            x => x.BackupCompletedAt = now, x => x.BackupCompletedAt = now.AddDays(1),
            x => x.RetainUntilUtc = now.AddMinutes(1), x => x.DatabaseName = "Wrong",
            x => x.IsEncrypted = false, x => x.FailureCode = "Failed", x => x.Status = "InProgress",
            x => x.BackupHistoryId = fresh.BackupHistoryId, x => x.Sha256Checksum = "bad"
        })
        {
            var row = Example();
            change(row);
            Assert.False(Allows(row));
        }
    }

    [Fact]
    public void UnfinishedOperationsBlockFurtherWork()
    {
        var dir = Directory.CreateTempSubdirectory("AGJournal-");
        try
        {
            var journal = new BackupRetentionJournal(dir.FullName);
            var id = Guid.NewGuid();
            var first = journal.PrepareScheduled(id);
            journal.MarkDeleting(first.OperationId);
            Assert.Throws<InvalidOperationException>(() => journal.PrepareScheduled(Guid.NewGuid()));
            journal.MarkCompleted(first.OperationId);
            Assert.Throws<InvalidOperationException>(() => journal.PrepareScheduled(id));
            Assert.Throws<InvalidOperationException>(() => journal.Prepare(Guid.NewGuid()));
            journal.PrepareScheduled(Guid.NewGuid());
            Assert.Equal(2, journal.Inspect().Count);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void PurgeChecksIdentityAndChecksumOnTheSameHandle()
    {
        Assert.True(OperatingSystem.IsWindows(), "Run this test on Windows.");
        var dir = Directory.CreateTempSubdirectory("AGQuarantine-");
        try
        {
            var storage = new BackupStorageOptions { RootDirectory = dir.FullName };
            Directory.CreateDirectory(storage.PackageDirectory);
            Directory.CreateDirectory(storage.RetentionQuarantineDirectory);
            var paths = new BackupRetentionQuarantinePaths(storage);
            var mover = new BackupRetentionHandleBoundMove(paths);
            var id = Guid.NewGuid();
            var bytes = RandomNumberGenerator.GetBytes(512);
            var hash = Convert.ToHexString(SHA256.HashData(bytes));
            File.WriteAllBytes(paths.GetPackagePath(id), bytes);
            var identity = new BackupRetentionMovePreflight(paths).Verify(id);
            mover.MoveVerified(id, identity);
            var file = paths.GetQuarantinePath(id);
            Assert.Throws<IOException>(() => mover.PurgeCommitted(id, identity with { SizeBytes = 1 }, hash));
            Assert.Throws<IOException>(() => mover.PurgeCommitted(id, identity, "invalid"));
            Assert.Equal(bytes, File.ReadAllBytes(file));
            mover.PurgeCommitted(id, identity, hash);
            Assert.False(File.Exists(file));
        }
        finally { dir.Delete(true); }
    }
}
