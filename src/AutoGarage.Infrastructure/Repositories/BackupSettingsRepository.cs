using System.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class BackupSettingsRepository : IBackupSettingsRepository
{
    private readonly AutoGarageDbContext _context;

    public BackupSettingsRepository(AutoGarageDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public Task<BackupSettings?> GetAsync(
        CancellationToken cancellationToken = default)
    {
        return _context.BackupSettings
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.BackupSettingsId == BackupSettings.DefaultId,
                cancellationToken);
    }

    public async Task<BackupSettings> UpdateAsync(
        Action<BackupSettings> updateAction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updateAction);

        var strategy = _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable, cancellationToken);

            var settings = await _context.BackupSettings
                .SingleOrDefaultAsync(
                    x => x.BackupSettingsId == BackupSettings.DefaultId,
                    cancellationToken);

            if (settings is null)
            {
                settings = new BackupSettings
                {
                    BackupSettingsId = BackupSettings.DefaultId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.BackupSettings.Add(settings);
            }

            updateAction(settings);

            settings.BackupSettingsId = BackupSettings.DefaultId;
            settings.IsEncryptionRequired = true;
            settings.VerifyAfterBackup = true;
            settings.CreatePreRestoreBackup = true;
            settings.TimeZone = "Asia/Muscat";
            ValidateRetentionSettings(settings);
            settings.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return settings;
        });
    }

    private static void ValidateRetentionSettings(
        BackupSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.DailyRetentionDays <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.DailyRetentionDays),
                "Daily backup retention must be greater than zero.");
        }

        if (settings.MonthlyRetentionMonths <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.MonthlyRetentionMonths),
                "Monthly backup retention must be greater than zero.");
        }
    }

}
