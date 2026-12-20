
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Backups.Retention;

internal sealed class BackupRetentionCatalogReader
{
    private readonly AutoGarageDbContext _context;

    public BackupRetentionCatalogReader(
        AutoGarageDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(nameof(context));
    }

    public Task<BackupHistory?> GetIncludingDeletedAsync(
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        return _context.BackupHistories
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.BackupHistoryId == backupId,
                cancellationToken);
    }
}
