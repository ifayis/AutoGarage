using System.Security.Cryptography;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Retention;

using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Retention;

public sealed class RetentionPhase13BTests
{
    private static BackupHistory Automatic(DateTime at)
    {
        var row = CreateBackup(at);
        row.BackupType = BackupType.Automatic.ToString();
        row.DatabaseName = "SyntheticOnly";
        return row;
    }

    [Fact]
    public async Task MixedCatalog_PreviewAndRotationRespectHolds()
    {
        var now = DateTime.UtcNow;
        var fresh = Automatic(now.AddMinutes(-1));
        var daily = Automatic(now.AddDays(-31));
        var monthly = Automatic(now.AddMonths(-13));
        monthly.IsMonthlyRecoveryPoint = true;
        var withinMonth = Automatic(now.AddMonths(-11));
        withinMonth.IsMonthlyRecoveryPoint = true;
        var withinDay = Automatic(now.AddDays(-29));
        var held = Automatic(now.AddDays(-90));
        held.RetainUntilUtc = now.AddDays(1);
        var pinned = Automatic(now.AddDays(-95));
        pinned.IsProtected = true;
        var incomplete = Automatic(now.AddDays(-100));
        incomplete.Status = "InProgress";
        incomplete.IsProtected = true;
        incomplete.IsSuccessful = incomplete.IsEncrypted = incomplete.IsVerified = false;
        incomplete.BackupCompletedAt = null;
        incomplete.Sha256Checksum = null;
        var manual = Automatic(now.AddYears(-2));
        manual.BackupType = "Manual";
        var recovery = Automatic(now.AddYears(-2));
        recovery.BackupType = "PreRestore";
        var rows = new[] { fresh, daily, monthly, withinMonth, withinDay,
            held, pinned, incomplete, manual, recovery };
        var plan = await CreateService(rows).GetPreviewAsync();
        Assert.Equal(rows.Length, plan.Count);
        string Decision(BackupHistory row) => plan.Single(x =>
            x.BackupHistoryId == row.BackupHistoryId).Decision;
        foreach (var row in new[]{ fresh, withinMonth, withinDay, held, pinned, incomplete })
            Assert.Equal("Retain", Decision(row));
        var rotation = rows.Where(x => Decision(x) == "PotentialCandidate" &&
            ScheduledRetention.CanRotate(x, fresh, "SyntheticOnly", now)).ToArray();
        Assert.Equal(new[] { daily.BackupHistoryId, monthly.BackupHistoryId },
            rotation.Select(x => x.BackupHistoryId).ToArray());
        Assert.All(rows, row => Assert.False(row.IsDeleted));
        Assert.Equal("InProgress", incomplete.Status);
        Assert.Null(incomplete.Sha256Checksum);
    }

    [Fact]
    public async Task OldNewestPointIsRetainedWhenNewerAttemptFailed()
    {
        var oldest = Automatic(DateTime.UtcNow.AddMonths(-18));
        var newestGood = Automatic(DateTime.UtcNow.AddMonths(-15));
        var failed = Automatic(DateTime.UtcNow.AddHours(-1));
        failed.Status = "Failed";
        failed.IsSuccessful = false;
        var plan = await CreateService(oldest, newestGood, failed).GetPreviewAsync();
        Assert.Equal(oldest.BackupHistoryId,
            Assert.Single(plan.Where(x => x.Decision == "PotentialCandidate")).BackupHistoryId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SyntheticPackage_RollbackOrPurge(bool rollback)
    {
        Assert.True(OperatingSystem.IsWindows(), "Windows file identity required.");
        var dir = Directory.CreateTempSubdirectory("AG-Phase13B-");
        try
        {
            var options = new BackupStorageOptions { RootDirectory = dir.FullName };
            Directory.CreateDirectory(options.PackageDirectory);
            Directory.CreateDirectory(options.RetentionQuarantineDirectory);
            var log = Directory.CreateDirectory(Path.Combine(dir.FullName, "journal"));
            var journal = new BackupRetentionJournal(log.FullName);
            var paths = new BackupRetentionQuarantinePaths(options);
            var mover = new BackupRetentionHandleBoundMove(paths);
            var preflight = new BackupRetentionMovePreflight(paths);
            var old = Automatic(DateTime.UtcNow.AddDays(-45));
            var fresh = Automatic(DateTime.UtcNow.AddHours(-1));
            var olderBytes = RandomNumberGenerator.GetBytes(1024);
            var newerBytes = RandomNumberGenerator.GetBytes(1024);
            old.Sha256Checksum = Convert.ToHexString(SHA256.HashData(olderBytes));
            fresh.Sha256Checksum = Convert.ToHexString(SHA256.HashData(newerBytes));
            var id = old.BackupHistoryId;
            var primary = paths.GetPackagePath(id);
            var destination = paths.GetQuarantinePath(id);
            var keep = paths.GetPackagePath(fresh.BackupHistoryId);
            File.WriteAllBytes(primary, olderBytes);
            File.WriteAllBytes(keep, newerBytes);
            var plan = await CreateService(old, fresh).GetPreviewAsync();
            Assert.Equal(id, Assert.Single(plan.Where(x => x.Decision == "PotentialCandidate")).BackupHistoryId);
            Assert.True(ScheduledRetention.CanRotate(old, fresh, "SyntheticOnly", DateTime.UtcNow));
            Assert.Empty(journal.Inspect());
            Assert.Equal(olderBytes, File.ReadAllBytes(primary));
            var expected = preflight.Verify(id);
            var op = journal.PrepareScheduled(id);
            journal.MarkDeleting(op.OperationId);
            mover.MoveVerified(id, expected);
            var reopened = new BackupRetentionJournal(log.FullName);
            Assert.Equal("Deleting", Assert.Single(reopened.Inspect()).State);
            Assert.Throws<InvalidOperationException>(() => reopened.PrepareScheduled(Guid.NewGuid()));
            Assert.False(File.Exists(primary));
            Assert.Equal(olderBytes, File.ReadAllBytes(destination));
            if (rollback)
            {
                reopened.MarkRollingBack(op.OperationId);
                mover.MoveBackVerified(id, expected);
                reopened.MarkRolledBack(op.OperationId);
                Assert.Equal("RolledBack", Assert.Single(reopened.Inspect()).State);
                Assert.Equal(olderBytes, File.ReadAllBytes(primary));
                Assert.Equal(expected, preflight.Verify(id));
            }
            else
            {
                // Catalog commit is simulated only in memory. No SQL connection.
                old.IsDeleted = true;
                Assert.Throws<IOException>(() => mover.PurgeCommitted(id, expected, fresh.Sha256Checksum!));
                Assert.Equal(olderBytes, File.ReadAllBytes(destination));
                mover.PurgeCommitted(id, expected, old.Sha256Checksum!);
                reopened.MarkCompleted(op.OperationId);
                Assert.Equal("Completed", Assert.Single(reopened.Inspect()).State);
                Assert.False(File.Exists(primary));
                reopened.PrepareScheduled(Guid.NewGuid());
                Assert.Equal(2, reopened.Inspect().Count);
            }
            Assert.False(File.Exists(destination));
            Assert.Equal(newerBytes, File.ReadAllBytes(keep));
        }
        finally { dir.Delete(true); }
    }

    private static BackupRetentionPreviewService CreateService(
        params BackupHistory[] histories)
    {
        return new BackupRetentionPreviewService(
            new FakeCatalog(histories),
            new FakeSettingsRepository());
    }

    private static BackupHistory CreateBackup(
        DateTime completedAt,
        bool isProtected = false,
        bool isMonthly = false)
    {
        var id = Guid.NewGuid();

        return new BackupHistory
        {
            BackupHistoryId = id,
            BackupFileName = $"{id:N}.agbackup",
            BackupStartedAt = completedAt.AddMinutes(-5),
            BackupCompletedAt = completedAt,
            Status = BackupStatus.Completed.ToString(),
            IsSuccessful = true,
            IsEncrypted = true,
            IsVerified = true,
            IncludesDatabase = true,
            FileSizeBytes = 1024,
            Sha256Checksum = new string('a', 64),
            IsProtected = isProtected,
            IsMonthlyRecoveryPoint = isMonthly
        };
    }

    private sealed class FakeCatalog : IBackupCatalogService
    {
        private readonly IReadOnlyList<BackupHistory> _histories;

        public FakeCatalog(IReadOnlyList<BackupHistory> histories)
        {
            _histories = histories;
        }

        public Task<IReadOnlyList<BackupHistory>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_histories);
        }

        public Task<BackupHistory?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                _histories.FirstOrDefault(
                    x => x.BackupHistoryId == id));
        }

        public Task UpsertAsync(
            BackupHistory entry,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException(
                "Test catalog is read-only.");
        }
    }

    private sealed class FakeSettingsRepository
        : IBackupSettingsRepository
    {
        public Task<BackupSettings?> GetAsync(
            CancellationToken cancellationToken = default)
        {
            BackupSettings settings = new()
            {
                DailyRetentionDays = 30,
                MonthlyRetentionMonths = 12
            };

            return Task.FromResult<BackupSettings?>(settings);
        }

        public Task<BackupSettings> UpdateAsync(
            Action<BackupSettings> updateAction,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException(
                "Test settings are read-only.");
        }
    }
}
