
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class StockMovementRepository : IStockMovementRepository
{
    private readonly AutoGarageDbContext _context;

    public StockMovementRepository(AutoGarageDbContext context)
    {
        _context = context;
    }

    public async Task<(
        IReadOnlyList<StockMovement> Items,
        int TotalCount)> GetAllAsync(
        string? search,
        Guid? productId,
        string? movementType,
        string? referenceType,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<StockMovement> query = _context.StockMovements
            .AsNoTracking();

        if (productId.HasValue)
        {
            query = query.Where(
                x => x.ProductId == productId.Value);
        }

        if (!string.IsNullOrWhiteSpace(movementType))
        {
            var type = movementType.Trim();
            query = query.Where(x => x.MovementType == type);
        }

        if (!string.IsNullOrWhiteSpace(referenceType))
        {
            var type = referenceType.Trim();
            query = query.Where(x => x.ReferenceType == type);
        }

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.Date;
            query = query.Where(x => x.MovementDate >= start);
        }

        if (toDate.HasValue)
        {
            var endExclusive = toDate.Value.Date.AddDays(1);
            query = query.Where(x => x.MovementDate < endExclusive);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                (x.Product != null &&
                 (x.Product.ProductCode.Contains(term) ||
                  x.Product.ProductName.Contains(term))) ||
                (x.Notes != null && x.Notes.Contains(term)) ||
                (x.InventoryLot != null &&
                     x.InventoryLot.LotNumber.Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.MovementDate)
            .ThenByDescending(x => x.CreatedAt)
            .ThenBy(x => x.StockMovementId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.Product)
            .Include(x => x.InventoryLot)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<StockMovement?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.StockMovements
            .AsNoTracking()
            .Include(x => x.Product)
            .Include(x => x.InventoryLot)
            .FirstOrDefaultAsync(
                x => x.StockMovementId == id,
                cancellationToken);
    }
}
