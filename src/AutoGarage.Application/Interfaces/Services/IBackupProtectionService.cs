using AutoGarage.Application.Features.Backups;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupProtectionService
{
    Task<BackupHistoryResponse?> SetProtectionAsync(
        Guid backupHistoryId,
        bool isProtected,
        long administratorId,
        CancellationToken cancellationToken = default);
}