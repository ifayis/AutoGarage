using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IBackupSettingsRepository
{
    Task<BackupSettings?> GetAsync(CancellationToken cancellationToken = default);
    Task<BackupSettings> UpdateAsync(Action<BackupSettings> updateAction, CancellationToken cancellationToken = default);
}
