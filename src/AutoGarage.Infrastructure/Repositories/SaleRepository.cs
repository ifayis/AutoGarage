
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;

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
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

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
            .AnyAsync(
                x => x.CustomerId == customerId
                     && x.IsActive
                     && !x.IsDeleted,
                cancellationToken);
    }

    public async Task<Sale?> CreateAndCompleteAsync(
        Sale sale,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sale);

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            if (sale.SaleId == Guid.Empty)
                throw new InvalidOperationException("Sale ID is required.");

            if (sale.SaleItems.Count == 0)
                throw new InvalidOperationException("The sale has no items.");

            if (sale.Status != "Completed")
                throw new InvalidOperationException(
                    "A direct sale must be created with Completed status.");

            if (sale.SaleItems.Any(x =>
                    x.Quantity <= 0 ||
                    x.ProductId == Guid.Empty))
            {
                throw new InvalidOperationException(
                    "Sale items must have valid product IDs and positive quantities.");
            }

            if (sale.SaleItems.GroupBy(x => x.ProductId)
                .Any(group => group.Count() > 1))
            {
                throw new InvalidOperationException(
                    "Each product must appear only once in a sale.");
            }

            // Recheck product availability inside the transaction.
            var productIds = sale.SaleItems
                .Select(x => x.ProductId)
                .Distinct()
                .ToArray();

            var activeProductIds = await _context.Products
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

            if (sale.CustomerId.HasValue)
            {
                var customerIsValid = await _context.Customers
                    .AnyAsync(
                        x => x.CustomerId == sale.CustomerId.Value
                             && x.IsActive
                             && !x.IsDeleted,
                        cancellationToken);

                if (!customerIsValid)
                {
                    throw new InvalidOperationException(
                        "The selected customer is inactive or unavailable.");
                }
            }

            var balances = await _context.StockBalances
                .Where(x => productIds.Contains(x.ProductId))
                .ToDictionaryAsync(x => x.ProductId, cancellationToken);

            // FIFO: oldest received lot first, with a deterministic tie-breaker.
            var lots = await _context.InventoryLots
                .Where(x => productIds.Contains(x.ProductId)
                            && x.RemainingQuantity > 0
                            && !x.IsExhausted)
                .OrderBy(x => x.ReceivedDate)
                .ThenBy(x => x.InventoryLotId)
                .ToListAsync(cancellationToken);

            var lotsByProduct = lots
                .GroupBy(x => x.ProductId)
                .ToDictionary(group => group.Key, group => group.ToList());

            // Validate all stock before making any inventory changes.
            foreach (var item in sale.SaleItems)
            {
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
                {
                    throw new InvalidOperationException(
                        $"FIFO inventory lots are insufficient for product {item.ProductId}.");
                }
            }

            // Add the sale and its items in the same transaction.
            _context.Sales.Add(sale);

            decimal totalCostOfGoodsSold = 0m;
            var now = DateTime.Now;

            foreach (var item in sale.SaleItems)
            {
                var remainingToAllocate = item.Quantity;
                decimal itemCost = 0m;

                foreach (var lot in lotsByProduct[item.ProductId])
                {
                    if (remainingToAllocate == 0)
                        break;

                    var allocatedQuantity = Math.Min(
                        remainingToAllocate,
                        lot.RemainingQuantity);

                    if (allocatedQuantity <= 0)
                        continue;

                    var allocationCost = RoundMoney(
                        allocatedQuantity * lot.UnitCost);

                    _context.SaleItemCostAllocations.Add(
                        new SaleItemCostAllocation
                        {
                            SaleItemCostAllocationId = Guid.NewGuid(),
                            SaleItemId = item.SaleItemId,
                            InventoryLotId = lot.InventoryLotId,
                            QuantityAllocated = allocatedQuantity,
                            UnitCost = lot.UnitCost,
                            TotalCost = allocationCost,
                            CreatedAt = now
                        });

                    lot.RemainingQuantity -= allocatedQuantity;
                    lot.IsExhausted = lot.RemainingQuantity == 0;

                    _context.StockMovements.Add(
                        new StockMovement
                        {
                            StockMovementId = Guid.NewGuid(),
                            ProductId = item.ProductId,
                            InventoryLotId = lot.InventoryLotId,
                            MovementType = "SaleIssue",
                            QuantityIn = 0,
                            QuantityOut = allocatedQuantity,
                            UnitCost = lot.UnitCost,
                            ReferenceType = "Sale",
                            ReferenceId = sale.SaleId,
                            MovementDate = now,
                            Notes = sale.InvoiceNumber,
                            CreatedAt = now
                        });

                    itemCost += allocationCost;
                    remainingToAllocate -= allocatedQuantity;
                }

                if (remainingToAllocate != 0)
                {
                    throw new InvalidOperationException(
                        "Unable to allocate the full quantity from FIFO lots.");
                }

                var balance = balances[item.ProductId];
                balance.QuantityOnHand -= item.Quantity;
                balance.LastMovementAt = now;
                balance.UpdatedAt = now;

                item.CostOfGoodsSold = RoundMoney(itemCost);

                // VAT is excluded from gross profit.
                item.GrossProfit = RoundMoney(
                    item.UnitSellingPrice * item.Quantity
                    - item.DiscountAmount
                    - item.CostOfGoodsSold);

                totalCostOfGoodsSold += item.CostOfGoodsSold;
            }

            sale.CostOfGoodsSold = RoundMoney(totalCostOfGoodsSold);

            // Labour charge is included as revenue because this schema does
            // not store a separate labour cost.
            sale.GrossProfit = RoundMoney(
                sale.SubTotal
                - sale.DiscountAmount
                + sale.LabourCharge
                - sale.CostOfGoodsSold);

            sale.UpdatedAt = now;

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return await GetByIdAsync(sale.SaleId, cancellationToken);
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
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var sale = await _context.Sales
                .AsNoTracking()
                .Where(x => x.SaleId == saleId && !x.IsDeleted)
                .Select(x => new
                {
                    x.SaleId,
                    x.GrandTotal,
                    x.Status
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (sale is null)
                return null;

            if (sale.Status != "Completed")
            {
                throw new InvalidOperationException(
                    "Payments can only be added to completed sales.");
            }

            if (payment.Amount <= 0m)
            {
                throw new ArgumentException(
                    "Payment amount must be greater than zero.");
            }

            var alreadyPaid = await _context.SalePayments
                .Where(x => x.SaleId == saleId)
                .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;

            var remainingBalance = sale.GrandTotal - alreadyPaid;

            if (remainingBalance <= 0m)
            {
                throw new InvalidOperationException(
                    "This sale has already been paid in full.");
            }

            if (payment.Amount > remainingBalance)
            {
                throw new InvalidOperationException(
                    "Payment exceeds the remaining balance.");
            }

            payment.SalePaymentId = payment.SalePaymentId == Guid.Empty
                ? Guid.NewGuid()
                : payment.SalePaymentId;

            payment.SaleId = sale.SaleId;

            _context.SalePayments.Add(payment);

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

    private static decimal RoundMoney(decimal amount) =>
        Math.Round(amount, 3, MidpointRounding.AwayFromZero);
}
