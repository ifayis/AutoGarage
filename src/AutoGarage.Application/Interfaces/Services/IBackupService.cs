using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupService
{
    Task<BackupOperationResponse> CreateAsync(CreateBackupRequest request, CancellationToken cancellationToken = default);
    Task<BackupHistoryPagedResponse> GetAllAsync(BackupHistoryRequest request, CancellationToken cancellationToken = default);
    Task<BackupHistoryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<BackupHistoryResponse?> SetProtectionAsync(Guid id, BackupProtectionRequest request, CancellationToken cancellationToken = default);
    Task<BackupImportResponse> ImportAsync(Stream content, string? recoveryPassphrase, CancellationToken cancellationToken = default);
    Task<BackupDownloadResponse?> DownloadAsync(Guid id, CancellationToken cancellationToken = default);
}
