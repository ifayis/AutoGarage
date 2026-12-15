using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupRestoreService
{
    Task<BackupRestoreResponse> RestoreAsync(Guid id, RestoreBackupRequest request, CancellationToken cancellationToken = default);
}
