
using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupSettingsService
{
    Task<BackupSettings?> GetAsync(
        CancellationToken cancellationToken = default);

    Task<BackupSettings> UpdateSchedulingAsync(
        UpdateBackupSchedulingRequest request,
        CancellationToken cancellationToken = default);

    Task<BackupSettings> UpdateRetentionAsync(
        UpdateBackupRetentionRequest request,
        CancellationToken cancellationToken = default);
}
