using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupSettingsService
{
    Task<BackupSettingsResponse> GetAsync(CancellationToken cancellationToken = default);
    Task<BackupSettingsResponse> UpdateAsync(BackupSettingsRequest request, CancellationToken cancellationToken = default);
}
