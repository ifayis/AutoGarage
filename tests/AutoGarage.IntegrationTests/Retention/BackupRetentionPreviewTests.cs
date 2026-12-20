
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Retention;

public sealed class BackupRetentionPreviewTests
{
    [Fact]
    public async Task ProtectedBackup_IsAlwaysRetained()
    {
        var oldBackup = CreateBackup(
            DateTime.UtcNow.AddDays(-90),
            isProtected: true);

        var newestBackup = CreateBackup(
            DateTime.UtcNow.AddDays(-1));

        var result = await CreateService(
            oldBackup, newestBackup).GetPreviewAsync();

        var item = Assert.Single(result.Where(
            x => x.BackupHistoryId == oldBackup.BackupHistoryId));

        Assert.Equal("Retain", item.Decision);
    }

    [Fact]
    public async Task NewestVerifiedBackup_IsAlwaysRetained()
    {
        var backup = CreateBackup(
            DateTime.UtcNow.AddDays(-90));

        var result = await CreateService(
            backup).GetPreviewAsync();

        Assert.Equal(
            "Retain",
            Assert.Single(result).Decision);
    }

    [Fact]
    public async Task ExpiredOlderBackup_IsPotentialCandidate()
    {
        var oldBackup = CreateBackup(
            DateTime.UtcNow.AddDays(-45));

        var newestBackup = CreateBackup(
            DateTime.UtcNow.AddDays(-1));

        var result = await CreateService(
            oldBackup, newestBackup).GetPreviewAsync();

        var item = Assert.Single(result.Where(
            x => x.BackupHistoryId == oldBackup.BackupHistoryId));

        Assert.Equal("PotentialCandidate", item.Decision);
    }

    [Fact]
    public async Task MonthlyRecoveryPoint_UsesMonthlyRetention()
    {
        var oldMonthly = CreateBackup(
            DateTime.UtcNow.AddMonths(-14),
            isMonthly: true);

        var newestBackup = CreateBackup(
            DateTime.UtcNow.AddDays(-1));

        var result = await CreateService(
            oldMonthly, newestBackup).GetPreviewAsync();

        var item = Assert.Single(result.Where(
            x => x.BackupHistoryId == oldMonthly.BackupHistoryId));

        Assert.Equal("PotentialCandidate", item.Decision);
    }

    [Fact]
    public async Task FailedBackup_IsNeverCandidate()
    {
        var failed = CreateBackup(
            DateTime.UtcNow.AddDays(-100));

        failed.Status = BackupStatus.Failed.ToString();
        failed.IsSuccessful = false;

        var newestBackup = CreateBackup(
            DateTime.UtcNow.AddDays(-1));

        var result = await CreateService(
            failed, newestBackup).GetPreviewAsync();

        var item = Assert.Single(result.Where(
            x => x.BackupHistoryId == failed.BackupHistoryId));

        Assert.Equal("Retain", item.Decision);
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
