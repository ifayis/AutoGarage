
using AutoGarage.Application.Features.Backups;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupCreationWorkflow
{
    Task<BackupOperationResponse> CreateAsync(
        CreateBackupRequest request,
        CancellationToken cancellationToken = default);
}
