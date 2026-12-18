using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class BackupHistoryRepository : IBackupHistoryRepository
{
    private readonly AutoGarageDbContext _context;

    public BackupHistoryRepository(AutoGarageDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public Task<BackupHistory?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Backup ID must not be empty.", nameof(id));

        return _context.BackupHistories
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.BackupHistoryId == id,
                cancellationToken);
    }

    public async Task UpsertAsync(
        BackupHistory entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (entry.BackupHistoryId == Guid.Empty)
            throw new ArgumentException(
                "Backup history ID must not be empty.", nameof(entry));

        var existing = await _context.BackupHistories
            .SingleOrDefaultAsync(
                x => x.BackupHistoryId == entry.BackupHistoryId,
                cancellationToken);

        if (existing is null)
        {
            _context.BackupHistories.Add(entry);
        }
        else if (!ReferenceEquals(existing, entry))
        {
            _context.Entry(existing).CurrentValues.SetValues(entry);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
