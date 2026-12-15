using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupCatalogService
{
    Task UpsertAsync(BackupHistory entry, CancellationToken cancellationToken = default);
    Task<BackupHistory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BackupHistory>> GetAllAsync(CancellationToken cancellationToken = default);
}
