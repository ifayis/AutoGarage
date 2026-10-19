using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class PurchaseRepository : IPurchaseRepository
{
    private readonly AutoGarageDbContext _db;

    public PurchaseRepository(AutoGarageDbContext db) => _db = db;

    public async Task<(IReadOnlyList<Purchase> Items, int TotalCount)> GetAllAsync(
        string? search,
        Guid? supplierId,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Purchases.AsNoTracking().Where(x => !x.IsDeleted);

        if (supplierId.HasValue)
            query = query.Where(x => x.SupplierId == supplierId.Value);

        if (fromDate.HasValue)
            query = query.Where(x => x.PurchaseDate >= fromDate.Value.Date);

        if (toDate.HasValue)
        {
            var exclusiveEnd = toDate.Value.Date.AddDays(1);
            query = query.Where(x => x.PurchaseDate < exclusiveEnd);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.PurchaseNumber.Contains(term) ||
                (x.SupplierInvoiceNo != null && x.SupplierInvoiceNo.Contains(term)) ||
                (x.Supplier != null && x.Supplier.CompanyName.Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.PurchaseDate)
            .ThenByDescending(x => x.PurchaseNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.Supplier)
            .Include(x => x.PurchaseItems)
                .ThenInclude(x => x.Product)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<Purchase?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Purchases
            .AsNoTracking()
            .Where(x => x.PurchaseId == id && !x.IsDeleted)
            .Include(x => x.Supplier)
            .Include(x => x.PurchaseItems)
                .ThenInclude(x => x.Product)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Supplier?> GetActiveSupplierAsync(Guid supplierId, CancellationToken cancellationToken = default) =>
        _db.Suppliers.FirstOrDefaultAsync(
            x => x.SupplierId == supplierId && !x.IsDeleted && x.IsActive,
            cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Product>> GetActiveProductsByIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        if (productIds.Count == 0)
            return new Dictionary<Guid, Product>();

        return await _db.Products
            .Where(x => productIds.Contains(x.ProductId) && !x.IsDeleted && x.IsActive)
            .ToDictionaryAsync(x => x.ProductId, cancellationToken);
    }

    public Task AddAsync(Purchase purchase, CancellationToken cancellationToken = default) =>
        _db.Purchases.AddAsync(purchase, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _db.SaveChangesAsync(cancellationToken);

    public async Task<Purchase?> ReceiveAsync(Guid purchaseId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);

        var purchase = await _db.Purchases
            .Include(x => x.Supplier)
            .Include(x => x.PurchaseItems)
                .ThenInclude(x => x.Product)
            .FirstOrDefaultAsync(
                x => x.PurchaseId == purchaseId && !x.IsDeleted,
                cancellationToken);

        if (purchase is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        if (!string.Equals(purchase.Status, "Draft", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Only draft purchases can be received. This purchase may already have updated stock.");

        if (purchase.PurchaseItems.Count == 0)
            throw new InvalidOperationException("A purchase without items cannot be received.");

        var now = DateTime.UtcNow;
        foreach (var item in purchase.PurchaseItems)
        {
            if (item.Quantity <= 0 || item.UnitCost < 0)
                throw new InvalidOperationException("Purchase item quantity and unit cost are invalid.");

            var lineBaseAmount = item.Quantity * item.UnitCost;
            var discountShare = purchase.SubTotal == 0m
                ? 0m
                : decimal.Round(
                    purchase.DiscountAmount * lineBaseAmount / purchase.SubTotal,
                    3,
                    MidpointRounding.AwayFromZero);

            var effectiveUnitCost = decimal.Round(
                (lineBaseAmount - discountShare) / item.Quantity,
                3,
                MidpointRounding.AwayFromZero);

            var lot = new InventoryLot
            {
                InventoryLotId = Guid.NewGuid(),
                ProductId = item.ProductId,
                PurchaseItemId = item.PurchaseItemId,
                LotNumber = $"{purchase.PurchaseNumber}-{item.PurchaseItemId.ToString("N")[..6].ToUpperInvariant()}",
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
                InventoryLotId = lot.InventoryLotId,
                MovementType = "PurchaseReceipt",
                QuantityIn = item.Quantity,
                QuantityOut = 0,
                UnitCost = effectiveUnitCost,
                ReferenceType = "Purchase",
                // ReferenceId is a legacy nullable long; PurchaseId is a Guid.
                // Keep it null rather than truncating or converting the Guid.
                ReferenceId = null,
                MovementDate = now,
                Notes = purchase.PurchaseNumber,
                CreatedAt = now
            });

            var balance = await _db.StockBalances
                .FirstOrDefaultAsync(x => x.ProductId == item.ProductId, cancellationToken);

            if (balance is null)
            {
                balance = new StockBalance
                {
                    StockBalanceId = Guid.NewGuid(),
                    ProductId = item.ProductId,
                    QuantityOnHand = item.Quantity,
                    LastMovementAt = now,
                    UpdatedAt = now
                };
                _db.StockBalances.Add(balance);
            }
            else
            {
                balance.QuantityOnHand += item.Quantity;
                balance.LastMovementAt = now;
                balance.UpdatedAt = now;
            }
        }

        purchase.Status = "Received";
        purchase.UpdatedAt = now;

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Reload after commit so the response contains current navigation data.
        return await _db.Purchases
            .AsNoTracking()
            .Where(x => x.PurchaseId == purchaseId && !x.IsDeleted)
            .Include(x => x.Supplier)
            .Include(x => x.PurchaseItems)
                .ThenInclude(x => x.Product)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
