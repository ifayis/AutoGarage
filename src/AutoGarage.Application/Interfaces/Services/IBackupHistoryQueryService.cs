using AutoGarage.Application.Features.Backups;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupHistoryQueryService
{
    Task<BackupHistoryPagedResponse> GetHistoryAsync(
        BackupHistoryRequest request,
        CancellationToken cancellationToken = default);

    Task<BackupHistoryResponse?> GetDetailsAsync(
        Guid backupHistoryId,
        CancellationToken cancellationToken = default);
}