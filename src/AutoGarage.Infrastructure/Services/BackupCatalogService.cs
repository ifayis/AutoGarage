
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Backups;

public sealed class BackupCatalogService : IBackupCatalogService
{
    private readonly IBackupHistoryRepository _repository;
    private readonly AutoGarageDbContext _context;

    public BackupCatalogService(
        IBackupHistoryRepository repository,
        AutoGarageDbContext context)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));

        _context = context ??
            throw new ArgumentNullException(nameof(context));
    }

    public Task UpsertAsync(
        BackupHistory entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return _repository.UpsertAsync(
            entry,
            cancellationToken);
    }

    public Task<BackupHistory?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetByIdAsync(
            id,
            cancellationToken);
    }

    public async Task<IReadOnlyList<BackupHistory>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.BackupHistories
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.BackupStartedAt)
            .ToListAsync(cancellationToken);
    }
}
