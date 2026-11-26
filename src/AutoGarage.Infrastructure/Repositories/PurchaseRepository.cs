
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

    public async Task<Purchase?> UpdateAsync(
        Guid id,
        Purchase updatedPurchase,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updatedPurchase);

        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var purchase = await _db.Purchases
                .Include(x => x.PurchaseItems)
                    .ThenInclude(x => x.InventoryLots)
                .FirstOrDefaultAsync(
                    x => x.PurchaseId == id && !x.IsDeleted,
                    cancellationToken);

            if (purchase is null)
                return null;

            if (purchase.Status != "Received")
                throw new InvalidOperationException(
                    "Only received purchases can be updated.");

            var supplierExists = await _db.Suppliers.AnyAsync(
                x => x.SupplierId == updatedPurchase.SupplierId
                     && x.IsActive && !x.IsDeleted,
                cancellationToken);

            if (!supplierExists)
                throw new InvalidOperationException(
                    "The selected supplier is inactive or unavailable.");

            var oldItems = purchase.PurchaseItems
                .OrderBy(x => x.ProductId)
                .ToList();

            var newItems = updatedPurchase.PurchaseItems
                .OrderBy(x => x.ProductId)
                .ToList();

            if (oldItems.Count != newItems.Count ||
                !oldItems.Select(x => x.ProductId)
                    .SequenceEqual(newItems.Select(x => x.ProductId)))
            {
                throw new InvalidOperationException(
                    "Updating purchase product lines is not supported. " +
                    "The existing products must remain unchanged.");
            }

            var allLots = oldItems.SelectMany(x => x.InventoryLots).ToList();

            if (allLots.Count != oldItems.Count ||
                allLots.Any(x => x.RemainingQuantity != x.OriginalQuantity))
            {
                throw new InvalidOperationException(
                    "This purchase cannot be updated because its inventory " +
                    "has already been consumed or its lots are inconsistent.");
            }

            var lotIds = allLots.Select(x => x.InventoryLotId).ToArray();

            var hasAllocations = await _db.SaleItemCostAllocations
                .AnyAsync(
                    x => lotIds.Contains(x.InventoryLotId),
                    cancellationToken);

            if (hasAllocations)
                throw new InvalidOperationException(
                    "This purchase cannot be updated because its inventory " +
                    "has been allocated to a sale.");

            var now = DateTime.UtcNow;

            // Update purchase header. Keep PurchaseNumber and CreatedAt unchanged.
            purchase.SupplierId = updatedPurchase.SupplierId;
            purchase.PurchaseDate = updatedPurchase.PurchaseDate;
            purchase.SubTotal = updatedPurchase.SubTotal;
            purchase.DiscountAmount = updatedPurchase.DiscountAmount;
            purchase.VATAmount = updatedPurchase.VATAmount;
            purchase.GrandTotal = updatedPurchase.GrandTotal;
            purchase.Notes = updatedPurchase.Notes;
            purchase.UpdatedAt = now;

            foreach (var oldItem in oldItems)
            {
                var newItem = newItems.Single(
                    x => x.ProductId == oldItem.ProductId);

                var oldQuantity = oldItem.Quantity;
                var newQuantity = newItem.Quantity;
                var quantityDifference = newQuantity - oldQuantity;

                var lot = oldItem.InventoryLots.Single();

                var lineAmount = newItem.UnitCost * newItem.Quantity;
                var discountShare = updatedPurchase.SubTotal <= 0m
                    ? 0m
                    : decimal.Round(
                        updatedPurchase.DiscountAmount *
                        lineAmount / updatedPurchase.SubTotal,
                        3,
                        MidpointRounding.AwayFromZero);

                var effectiveUnitCost = decimal.Round(
                    (lineAmount - discountShare) / newItem.Quantity,
                    3,
                    MidpointRounding.AwayFromZero);

                if (effectiveUnitCost < 0m)
                    throw new InvalidOperationException(
                        "Effective unit cost cannot be negative.");

                oldItem.Quantity = newItem.Quantity;
                oldItem.UnitCost = newItem.UnitCost;
                oldItem.VATRate = newItem.VATRate;
                oldItem.VATAmount = newItem.VATAmount;
                oldItem.LineTotal = newItem.LineTotal;

                lot.OriginalQuantity = newQuantity;
                lot.RemainingQuantity = newQuantity;
                lot.UnitCost = effectiveUnitCost;
                lot.IsExhausted = false;

                if (quantityDifference != 0)
                {
                    var balance = await _db.StockBalances
                        .FirstOrDefaultAsync(
                            x => x.ProductId == oldItem.ProductId,
                            cancellationToken);

                    if (balance is null ||
                        balance.QuantityOnHand + quantityDifference < 0)
                    {
                        throw new InvalidOperationException(
                            $"Stock balance cannot be adjusted for product " +
                            $"{oldItem.ProductId}.");
                    }

                    balance.QuantityOnHand += quantityDifference;
                    balance.LastMovementAt = now;
                    balance.UpdatedAt = now;
                }

                _db.StockMovements.Add(new StockMovement
                {
                    StockMovementId = Guid.NewGuid(),
                    ProductId = oldItem.ProductId,
                    InventoryLotId = lot.InventoryLotId,
                    MovementType = "PurchaseAdjustment",
                    QuantityIn = Math.Max(quantityDifference, 0),
                    QuantityOut = Math.Max(-quantityDifference, 0),
                    UnitCost = effectiveUnitCost,
                    ReferenceType = "Purchase",
                    ReferenceId = purchase.PurchaseId,
                    MovementDate = now,
                    Notes = $"Updated purchase {purchase.PurchaseNumber}",
                    CreatedAt = now
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return await _db.Purchases
                .AsNoTracking()
                .Include(x => x.Supplier)
                .Include(x => x.PurchaseItems)
                    .ThenInclude(x => x.Product)
                .FirstOrDefaultAsync(
                    x => x.PurchaseId == id,
                    cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var purchase = await _db.Purchases
                .Include(x => x.PurchaseItems)
                    .ThenInclude(x => x.InventoryLots)
                .FirstOrDefaultAsync(
                    x => x.PurchaseId == id && !x.IsDeleted,
                    cancellationToken);

            if (purchase is null)
                return false;

            var lots = purchase.PurchaseItems
                .SelectMany(x => x.InventoryLots)
                .ToList();

            if (lots.Count != purchase.PurchaseItems.Count ||
                lots.Any(x => x.RemainingQuantity != x.OriginalQuantity))
            {
                throw new InvalidOperationException(
                    "This purchase cannot be deleted because some of its " +
                    "inventory has already been consumed or its lots are inconsistent.");
            }

            var lotIds = lots.Select(x => x.InventoryLotId).ToArray();

            var hasAllocations = await _db.SaleItemCostAllocations
                .AnyAsync(
                    x => lotIds.Contains(x.InventoryLotId),
                    cancellationToken);

            if (hasAllocations)
                throw new InvalidOperationException(
                    "This purchase cannot be deleted because its inventory " +
                    "has been allocated to a sale.");

            var now = DateTime.UtcNow;

            foreach (var group in purchase.PurchaseItems.GroupBy(x => x.ProductId))
            {
                var quantityToRemove = group.Sum(x => x.Quantity);

                var balance = await _db.StockBalances
                    .FirstOrDefaultAsync(
                        x => x.ProductId == group.Key,
                        cancellationToken);

                if (balance is null ||
                    balance.QuantityOnHand < quantityToRemove)
                {
                    throw new InvalidOperationException(
                        $"Stock balance is insufficient to reverse product {group.Key}.");
                }

                balance.QuantityOnHand -= quantityToRemove;
                balance.LastMovementAt = now;
                balance.UpdatedAt = now;
            }

            foreach (var lot in lots)
            {
                lot.RemainingQuantity = 0;
                lot.IsExhausted = true;

                _db.StockMovements.Add(new StockMovement
                {
                    StockMovementId = Guid.NewGuid(),
                    ProductId = lot.ProductId,
                    InventoryLotId = lot.InventoryLotId,
                    MovementType = "PurchaseReversal",
                    QuantityIn = 0,
                    QuantityOut = lot.OriginalQuantity,
                    UnitCost = lot.UnitCost,
                    ReferenceType = "Purchase",
                    ReferenceId = purchase.PurchaseId,
                    MovementDate = now,
                    Notes = $"Deleted purchase {purchase.PurchaseNumber}",
                    CreatedAt = now
                });
            }

            purchase.IsDeleted = true;
            purchase.DeletedAt = now;
            purchase.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var purchase = await _db.Purchases
                .Include(x => x.PurchaseItems)
                    .ThenInclude(x => x.InventoryLots)
                .FirstOrDefaultAsync(
                    x => x.PurchaseId == id && x.IsDeleted,
                    cancellationToken);

            if (purchase is null)
                return false;

            var lots = purchase.PurchaseItems
                .SelectMany(x => x.InventoryLots)
                .ToList();

            if (lots.Count != purchase.PurchaseItems.Count ||
                lots.Any(x => x.RemainingQuantity != 0 || !x.IsExhausted))
            {
                throw new InvalidOperationException(
                    "The original inventory lots cannot be safely restored.");
            }

            var lotIds = lots.Select(x => x.InventoryLotId).ToArray();

            var hasAllocations = await _db.SaleItemCostAllocations
                .AnyAsync(
                    x => lotIds.Contains(x.InventoryLotId),
                    cancellationToken);

            if (hasAllocations)
                throw new InvalidOperationException(
                    "This purchase cannot be restored because its inventory " +
                    "has sale cost allocations.");

            var now = DateTime.UtcNow;

            foreach (var group in purchase.PurchaseItems.GroupBy(x => x.ProductId))
            {
                var quantityToAdd = group.Sum(x => x.Quantity);

                var balance = await _db.StockBalances
                    .FirstOrDefaultAsync(
                        x => x.ProductId == group.Key,
                        cancellationToken);

                if (balance is null)
                {
                    balance = new StockBalance
                    {
                        StockBalanceId = Guid.NewGuid(),
                        ProductId = group.Key,
                        QuantityOnHand = 0,
                        UpdatedAt = now
                    };

                    _db.StockBalances.Add(balance);
                }

                balance.QuantityOnHand += quantityToAdd;
                balance.LastMovementAt = now;
                balance.UpdatedAt = now;
            }

            foreach (var lot in lots)
            {
                lot.RemainingQuantity = lot.OriginalQuantity;
                lot.IsExhausted = false;

                _db.StockMovements.Add(new StockMovement
                {
                    StockMovementId = Guid.NewGuid(),
                    ProductId = lot.ProductId,
                    InventoryLotId = lot.InventoryLotId,
                    MovementType = "PurchaseRestore",
                    QuantityIn = lot.OriginalQuantity,
                    QuantityOut = 0,
                    UnitCost = lot.UnitCost,
                    ReferenceType = "Purchase",
                    ReferenceId = purchase.PurchaseId,
                    MovementDate = now,
                    Notes = $"Restored purchase {purchase.PurchaseNumber}",
                    CreatedAt = now
                });
            }

            purchase.IsDeleted = false;
            purchase.DeletedAt = null;
            purchase.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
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
