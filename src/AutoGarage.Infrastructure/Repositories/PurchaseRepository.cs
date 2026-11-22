
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class PurchaseRepository : IPurchaseRepository
{
    private readonly AutoGarageDbContext _db;

    public PurchaseRepository(AutoGarageDbContext db)
    {
        _db = db;
    }

    public async Task<(IReadOnlyList<Purchase> Items, int TotalCount)>
        GetAllAsync(
            string? search,
            Guid? supplierId,
            DateTime? fromDate,
            DateTime? toDate,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Purchase> query = _db.Purchases
            .AsNoTracking()
            .Where(x => !x.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.PurchaseNumber.Contains(term) ||
                (x.SupplierInvoiceNo != null &&
                 x.SupplierInvoiceNo.Contains(term)) ||
                (x.Notes != null && x.Notes.Contains(term)) ||
                (x.Supplier != null &&
                 x.Supplier.CompanyName.Contains(term)));
        }

        if (supplierId.HasValue)
        {
            query = query.Where(
                x => x.SupplierId == supplierId.Value);
        }

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.Date;
            query = query.Where(x => x.PurchaseDate >= start);
        }

        if (toDate.HasValue)
        {
            var endExclusive = toDate.Value.Date.AddDays(1);
            query = query.Where(x => x.PurchaseDate < endExclusive);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.PurchaseDate)
            .ThenByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.Supplier)
            .Include(x => x.PurchaseItems)
                .ThenInclude(x => x.Product)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<Purchase?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _db.Purchases
            .AsNoTracking()
            .Where(x => x.PurchaseId == id && !x.IsDeleted)
            .Include(x => x.Supplier)
            .Include(x => x.PurchaseItems)
                .ThenInclude(x => x.Product)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Supplier?> GetActiveSupplierAsync(
        Guid supplierId,
        CancellationToken cancellationToken = default)
    {
        return await _db.Suppliers
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.SupplierId == supplierId
                     && x.IsActive
                     && !x.IsDeleted,
                cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, Product>>
        GetActiveProductsByIdsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, Product>();
        }

        var ids = productIds.Distinct().ToArray();

        return await _db.Products
            .AsNoTracking()
            .Where(x => ids.Contains(x.ProductId)
                        && x.IsActive
                        && !x.IsDeleted)
            .ToDictionaryAsync(
                x => x.ProductId,
                cancellationToken);
    }

    public async Task<Purchase?> CreateAndReceiveAsync(
        Purchase purchase,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(purchase);

        if (purchase.PurchaseItems is null ||
            purchase.PurchaseItems.Count == 0)
        {
            throw new InvalidOperationException(
                "A purchase must contain at least one item.");
        }

        if (!string.Equals(
                purchase.Status,
                "Received",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "A purchase must have Received status.");
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var supplierExists = await _db.Suppliers.AnyAsync(
                x => x.SupplierId == purchase.SupplierId
                     && x.IsActive
                     && !x.IsDeleted,
                cancellationToken);

            if (!supplierExists)
            {
                throw new InvalidOperationException(
                    "The supplier is inactive or unavailable.");
            }

            var productIds = purchase.PurchaseItems
                .Select(x => x.ProductId)
                .Distinct()
                .ToArray();

            var activeProductIds = await _db.Products
                .Where(x => productIds.Contains(x.ProductId)
                            && x.IsActive
                            && !x.IsDeleted)
                .Select(x => x.ProductId)
                .ToListAsync(cancellationToken);

            if (activeProductIds.Count != productIds.Length)
            {
                throw new InvalidOperationException(
                    "One or more products are inactive or unavailable.");
            }

            var now = DateTime.UtcNow;

            // Add the purchase graph so the purchase and its items are saved
            // together with all inventory records in this transaction.
            _db.Purchases.Add(purchase);

            foreach (var item in purchase.PurchaseItems)
            {
                if (item.Quantity <= 0 || item.UnitCost < 0m)
                {
                    throw new InvalidOperationException(
                        "Quantity must be positive and unit cost cannot be negative.");
                }

                var lineAmount = item.Quantity * item.UnitCost;

                var discountShare = purchase.SubTotal <= 0m
                    ? 0m
                    : decimal.Round(
                        purchase.DiscountAmount *
                        lineAmount / purchase.SubTotal,
                        3,
                        MidpointRounding.AwayFromZero);

                var effectiveUnitCost = decimal.Round(
                    (lineAmount - discountShare) / item.Quantity,
                    3,
                    MidpointRounding.AwayFromZero);

                if (effectiveUnitCost < 0m)
                {
                    throw new InvalidOperationException(
                        "Effective unit cost cannot be negative.");
                }

                var lotId = Guid.NewGuid();

                var lot = new InventoryLot
                {
                    InventoryLotId = lotId,
                    ProductId = item.ProductId,
                    PurchaseItemId = item.PurchaseItemId,
                    LotNumber =
                        $"{purchase.PurchaseNumber}-{item.PurchaseItemId.ToString("N")[..6].ToUpperInvariant()}",
                    ReceivedDate = now,
                    OriginalQuantity = item.Quantity,
                    RemainingQuantity = item.Quantity,
                    UnitCost = effectiveUnitCost,
                    IsExhausted = false
                };

                _db.InventoryLots.Add(lot);

                _db.StockMovements.Add(new StockMovement
                {
                    StockMovementId = Guid.NewGuid(),
                    ProductId = item.ProductId,
                    InventoryLotId = lotId,
                    MovementType = "PurchaseReceipt",
                    QuantityIn = item.Quantity,
                    QuantityOut = 0,
                    UnitCost = effectiveUnitCost,
                    ReferenceType = "Purchase",
                    ReferenceId = purchase.PurchaseId,
                    MovementDate = now,
                    Notes = purchase.PurchaseNumber,
                    CreatedAt = now
                });
            }

            // Update stock balances once for each product.
            foreach (var group in purchase.PurchaseItems
                         .GroupBy(x => x.ProductId))
            {
                var quantityToAdd = group.Sum(x => x.Quantity);

                var balance = await _db.StockBalances
                    .FirstOrDefaultAsync(
                        x => x.ProductId == group.Key,
                        cancellationToken);

                if (balance is null)
                {
                    _db.StockBalances.Add(new StockBalance
                    {
                        StockBalanceId = Guid.NewGuid(),
                        ProductId = group.Key,
                        QuantityOnHand = quantityToAdd,
                        LastMovementAt = now,
                        UpdatedAt = now
                    });
                }
                else
                {
                    balance.QuantityOnHand += quantityToAdd;
                    balance.LastMovementAt = now;
                    balance.UpdatedAt = now;
                }
            }

            purchase.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            // Return the saved purchase with its related data.
            return await _db.Purchases
                .AsNoTracking()
                .Where(x =>
                    x.PurchaseId == purchase.PurchaseId &&
                    !x.IsDeleted)
                .Include(x => x.Supplier)
                .Include(x => x.PurchaseItems)
                    .ThenInclude(x => x.Product)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
