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

            // Mandatory protection cannot be disabled by an update callback.
            settings.BackupSettingsId = BackupSettings.DefaultId;
            settings.IsEncryptionRequired = true;
            settings.VerifyAfterBackup = true;
            settings.CreatePreRestoreBackup = true;
            settings.TimeZone = "Asia/Muscat";
            settings.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return settings;
        });
    }
}
