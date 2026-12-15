using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IBackupHistoryRepository
{
    Task<BackupHistory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task UpsertAsync(BackupHistory entry, CancellationToken cancellationToken = default);
}
