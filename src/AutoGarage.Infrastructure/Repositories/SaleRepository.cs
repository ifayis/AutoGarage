
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class SaleRepository : ISaleRepository
{
    private readonly AutoGarageDbContext _context;

    public SaleRepository(AutoGarageDbContext context)
    {
        _context = context;
    }

    public async Task<(IReadOnlyList<Sale> Items, int TotalCount)> GetAllAsync(
        string? search,
        DateTime? fromDate,
        DateTime? toDate,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Sales
            .AsNoTracking()
            .Where(x => !x.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.InvoiceNumber.Contains(term) ||
                (x.Notes != null && x.Notes.Contains(term)));
        }

        if (fromDate.HasValue)
            query = query.Where(x => x.SaleDate >= fromDate.Value.Date);

        if (toDate.HasValue)
        {
            var exclusiveEnd = toDate.Value.Date.AddDays(1);
            query = query.Where(x => x.SaleDate < exclusiveEnd);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var selectedStatus = status.Trim();
            query = query.Where(x => x.Status == selectedStatus);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.SaleDate)
            .ThenByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.Customer)
            .Include(x => x.SaleItems)
                .ThenInclude(x => x.Product)
            .Include(x => x.Payments)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<Sale?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Sales
            .AsNoTracking()
            .Where(x => x.SaleId == id && !x.IsDeleted)
            .Include(x => x.Customer)
            .Include(x => x.SaleItems)
                .ThenInclude(x => x.Product)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, Product>> GetActiveProductsByIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        var ids = productIds.Distinct().ToArray();

        return await _context.Products
            .AsNoTracking()
            .Where(x => ids.Contains(x.ProductId)
                        && x.IsActive
                        && !x.IsDeleted)
            .ToDictionaryAsync(x => x.ProductId, cancellationToken);
    }

    public Task<bool> CustomerExistsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        return _context.Customers
            .AsNoTracking()
            .AnyAsync(x => x.CustomerId == customerId, cancellationToken);
    }

    public async Task AddAsync(
        Sale sale,
        CancellationToken cancellationToken = default)
    {
        await _context.Sales.AddAsync(sale, cancellationToken);
    }

    public Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Sale?> CompleteAsync(
        Guid saleId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);

        try
        {
            var sale = await _context.Sales
                .Include(x => x.SaleItems)
                .FirstOrDefaultAsync(
                    x => x.SaleId == saleId && !x.IsDeleted,
                    cancellationToken);

            if (sale is null)
                return null;

            if (sale.Status != "Draft")
                throw new InvalidOperationException(
                    "Only draft sales can be completed.");

            if (sale.SaleItems.Count == 0)
                throw new InvalidOperationException(
                    "The sale has no items.");

            var productIds = sale.SaleItems
                .Select(x => x.ProductId)
                .Distinct()
                .ToArray();

            var balances = await _context.StockBalances
                .Where(x => productIds.Contains(x.ProductId))
                .ToDictionaryAsync(x => x.ProductId, cancellationToken);

            var lots = await _context.InventoryLots
                .Where(x => productIds.Contains(x.ProductId)
                            && x.RemainingQuantity > 0
                            && !x.IsExhausted)
                .OrderBy(x => x.ReceivedDate)
                .ThenBy(x => x.InventoryLotId)
                .ToListAsync(cancellationToken);

            var lotsByProduct = lots
                .GroupBy(x => x.ProductId)
                .ToDictionary(x => x.Key, x => x.ToList());

            foreach (var item in sale.SaleItems)
            {
                if (item.Quantity <= 0)
                    throw new InvalidOperationException(
                        "Sale quantities must be greater than zero.");

                if (!balances.TryGetValue(item.ProductId, out var balance)
                    || balance.QuantityOnHand < item.Quantity)
                {
                    throw new InvalidOperationException(
                        $"Insufficient stock for product {item.ProductId}.");
                }

                var availableLotQuantity = lotsByProduct.TryGetValue(
                    item.ProductId, out var productLots)
                    ? productLots.Sum(x => x.RemainingQuantity)
                    : 0;

                if (availableLotQuantity < item.Quantity)
                    throw new InvalidOperationException(
                        $"FIFO inventory lots are insufficient for product {item.ProductId}.");
            }

            decimal totalCostOfGoodsSold = 0m;

            foreach (var item in sale.SaleItems)
            {
                var remainingToAllocate = item.Quantity;
                decimal itemCost = 0m;

                var productLots = lotsByProduct[item.ProductId];

                foreach (var lot in productLots)
                {
                    if (remainingToAllocate == 0)
                        break;

                    var allocatedQuantity = Math.Min(
                        remainingToAllocate, lot.RemainingQuantity);

                    if (allocatedQuantity <= 0)
                        continue;

                    var allocationCost = Math.Round(
                        allocatedQuantity * lot.UnitCost,
                        3,
                        MidpointRounding.AwayFromZero);

                    _context.SaleItemCostAllocations.Add(
                        new SaleItemCostAllocation
                        {
                            SaleItemCostAllocationId = Guid.NewGuid(),
                            SaleItemId = item.SaleItemId,
                            InventoryLotId = lot.InventoryLotId,
                            QuantityAllocated = allocatedQuantity,
                            UnitCost = lot.UnitCost,
                            TotalCost = allocationCost,
                            CreatedAt = DateTime.Now
                        });

                    lot.RemainingQuantity -= allocatedQuantity;
                    lot.IsExhausted = lot.RemainingQuantity == 0;

                    _context.StockMovements.Add(new StockMovement
                    {
                        StockMovementId = Guid.NewGuid(),
                        ProductId = item.ProductId,
                        InventoryLotId = lot.InventoryLotId,
                        MovementType = "SaleIssue",
                        QuantityIn = 0,
                        QuantityOut = allocatedQuantity,
                        UnitCost = lot.UnitCost,
                        ReferenceType = "Sale",
                        // ReferenceId will be populated after its schema migration.
                        ReferenceId = null,
                        MovementDate = DateTime.Now,
                        Notes = sale.InvoiceNumber,
                        CreatedAt = DateTime.Now
                    });

                    itemCost += allocationCost;
                    remainingToAllocate -= allocatedQuantity;
                }

                if (remainingToAllocate != 0)
                    throw new InvalidOperationException(
                        "Unable to allocate the complete quantity from FIFO lots.");

                var stockBalance = balances[item.ProductId];
                stockBalance.QuantityOnHand -= item.Quantity;
                stockBalance.LastMovementAt = DateTime.Now;
                stockBalance.UpdatedAt = DateTime.Now;

                item.CostOfGoodsSold = Math.Round(
                    itemCost, 3, MidpointRounding.AwayFromZero);

                // Profit is based on the item selling value after its item discount
                // and its proportional share of the sale-wide discount.
                var itemRevenueBeforeOverallDiscount =
                    item.UnitSellingPrice * item.Quantity - item.DiscountAmount;

                var eligibleRevenue = sale.SaleItems.Sum(
                    x => x.UnitSellingPrice * x.Quantity - x.DiscountAmount);

                var overallDiscountShare = eligibleRevenue <= 0m
                    ? 0m
                    : Math.Round(
                        sale.DiscountAmount * itemRevenueBeforeOverallDiscount
                        / eligibleRevenue,
                        3,
                        MidpointRounding.AwayFromZero);

                var netItemRevenue = itemRevenueBeforeOverallDiscount
                                     - overallDiscountShare;

                item.GrossProfit = Math.Round(
                    netItemRevenue - item.CostOfGoodsSold,
                    3,
                    MidpointRounding.AwayFromZero);

                totalCostOfGoodsSold += item.CostOfGoodsSold;
            }

            sale.CostOfGoodsSold = Math.Round(
                totalCostOfGoodsSold, 3, MidpointRounding.AwayFromZero);

            // VAT is excluded from gross profit. Labour charge is included
            // as revenue; no separate labour cost is stored in this schema.
            sale.GrossProfit = Math.Round(
                sale.SubTotal
                - sale.SaleItems.Sum(x => x.DiscountAmount)
                - sale.DiscountAmount
                + sale.LabourCharge
                - sale.CostOfGoodsSold,
                3,
                MidpointRounding.AwayFromZero);

            sale.Status = "Completed";
            sale.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return await GetByIdAsync(saleId, cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<Sale?> AddPaymentAsync(
        Guid saleId,
        SalePayment payment,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);

        try
        {
            var sale = await _context.Sales
                .Include(x => x.Payments)
                .FirstOrDefaultAsync(
                    x => x.SaleId == saleId && !x.IsDeleted,
                    cancellationToken);

            if (sale is null)
                return null;

            if (sale.Status != "Completed")
                throw new InvalidOperationException(
                    "Payments can only be added to completed sales.");

            var alreadyPaid = sale.Payments.Sum(x => x.Amount);
            var remainingBalance = sale.GrandTotal - alreadyPaid;

            if (payment.Amount > remainingBalance)
                throw new InvalidOperationException(
                    "Payment exceeds the remaining balance.");

            payment.SaleId = sale.SaleId;
            sale.Payments.Add(payment);
            sale.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return await GetByIdAsync(saleId, cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
