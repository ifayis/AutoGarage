
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using AutoGarage.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class SaleRepository : ISaleRepository
{
    private readonly AutoGarageDbContext _context;

    private readonly ISaleInvoiceSnapshotService
        _invoiceSnapshotService;

    public SaleRepository(
        AutoGarageDbContext context,
        ISaleInvoiceSnapshotService invoiceSnapshotService)
    {
        _context = context;
        _invoiceSnapshotService = invoiceSnapshotService;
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
        page = Math.Clamp(page, 1, 1_000_000);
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
        {
            query = query.Where(x =>
                x.SaleDate >= fromDate.Value.Date);
        }

        if (toDate.HasValue)
        {
            var exclusiveEnd = toDate.Value.Date.AddDays(1);

            query = query.Where(x =>
                x.SaleDate < exclusiveEnd);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var selectedStatus = status.Trim();

            query = query.Where(x =>
                x.Status == selectedStatus);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var items = await query
            .OrderByDescending(x => x.SaleDate)
            .ThenByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.SaleId)

            .Skip((page - 1) * pageSize)
            .Take(pageSize)

            .Include(x => x.Customer)

            .Include(x => x.SaleItems)
                .ThenInclude(x => x.Product)

            .Include(x => x.SaleItems)
                .ThenInclude(x => x.CostAllocations)
                    .ThenInclude(x => x.InventoryLot)

            .Include(x => x.Payments)

            .AsSplitQuery()

            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<Sale?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Sales
            .AsNoTracking()

            .Where(x =>
                x.SaleId == id &&
                !x.IsDeleted)

            .Include(x => x.Customer)

            .Include(x => x.SaleItems)
                .ThenInclude(x => x.Product)

            .Include(x => x.SaleItems)
                .ThenInclude(x => x.CostAllocations)
                    .ThenInclude(x => x.InventoryLot)

            .Include(x => x.Payments)

            .AsSplitQuery()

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
            sale.InvoiceNumber =
                await NumberSequenceGenerator.GenerateNextAsync(
                    _context,
                    NumberSequenceNames.SalesInvoice,
                    cancellationToken);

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

            await ValidateCompanyVatInAsync(
                sale,
                cancellationToken);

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

                item.GrossProfit = RoundMoney(
                    item.UnitSellingPrice * item.Quantity
                    - item.DiscountAmount
                    - item.CostOfGoodsSold);

                totalCostOfGoodsSold += item.CostOfGoodsSold;
            }

            sale.CostOfGoodsSold = RoundMoney(totalCostOfGoodsSold);

            sale.GrossProfit = RoundMoney(
                sale.SubTotal
                - sale.DiscountAmount
                + sale.LabourCharge
                - sale.CostOfGoodsSold);

            sale.UpdatedAt = now;

            await _context.SaveChangesAsync(
                cancellationToken);


            await _invoiceSnapshotService.CaptureAsync(
                sale,
                isNewSale: true,
                cancellationToken: cancellationToken);

            await _context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }

        return await GetByIdAsync(
            sale.SaleId,
            cancellationToken);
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

            await _context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }

        return await GetByIdAsync(
            saleId,
            cancellationToken);
    }  

    public async Task<Sale?> UpdateAsync(
    Guid id,
    Guid? customerId,
    decimal discountAmount,
    decimal labourCharge,
    string? notes,
    CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var sale = await _context.Sales
                .Include(x => x.SaleItems)
                .Include(x => x.Payments)
                .FirstOrDefaultAsync(
                    x => x.SaleId == id && !x.IsDeleted,
                    cancellationToken);

            if (sale is null)
                return null;

            if (sale.Status != "Completed")
                throw new InvalidOperationException(
                    "Only completed sales can be updated.");

            if (sale.Payments.Any())
                throw new InvalidOperationException(
                    "A sale with payments cannot be updated.");

            if (discountAmount > sale.SubTotal)
                throw new ArgumentException(
                    "Discount cannot exceed the sale subtotal.");

            if (customerId.HasValue)
            {
                var customerExists = await _context.Customers
                    .AnyAsync(
                        x => x.CustomerId == customerId.Value
                             && x.IsActive
                             && !x.IsDeleted,
                        cancellationToken);

                if (!customerExists)
                    throw new ArgumentException(
                        "The selected customer is unavailable.");
            }

            var hasInvoiceSnapshot = await _context
                .SaleInvoiceSnapshots
                .AnyAsync(
                    x => x.SaleId == sale.SaleId,
                    cancellationToken);

            if (!hasInvoiceSnapshot)
            {
                await _invoiceSnapshotService.CaptureAsync(
                    sale,
                    isNewSale: false,
                    cancellationToken: cancellationToken);

                await _context.SaveChangesAsync(
                    cancellationToken);
            }

            sale.CustomerId = customerId;
            sale.DiscountAmount = RoundMoney(discountAmount);
            sale.LabourCharge = RoundMoney(labourCharge);
            sale.Notes = notes;
            sale.UpdatedAt = DateTime.Now;

            var remainingDiscount = sale.DiscountAmount;

            for (var i = 0; i < sale.SaleItems.Count; i++)
            {
                var item = sale.SaleItems.ElementAt(i);

                var itemSubtotal = RoundMoney(
                    item.UnitSellingPrice * item.Quantity);

                var allocatedDiscount = i == sale.SaleItems.Count - 1
                    ? remainingDiscount
                    : sale.SubTotal <= 0m
                        ? 0m
                        : RoundMoney(
                            sale.DiscountAmount * itemSubtotal / sale.SubTotal);

                allocatedDiscount = Math.Clamp(
                    allocatedDiscount,
                    0m,
                    Math.Max(0m, remainingDiscount));

                remainingDiscount = RoundMoney(
                    remainingDiscount - allocatedDiscount);

                item.DiscountAmount = allocatedDiscount;

                var taxableAmount = RoundMoney(
                    itemSubtotal - allocatedDiscount);

                item.VATAmount = RoundMoney(
                    taxableAmount * item.VATRate / 100m);

                item.LineTotal = RoundMoney(
                    taxableAmount + item.VATAmount);

                item.GrossProfit = RoundMoney(
                    itemSubtotal
                    - allocatedDiscount
                    - item.CostOfGoodsSold);
            }

            sale.VATAmount = RoundMoney(
                sale.SaleItems.Sum(x => x.VATAmount));

            sale.GrandTotal = RoundMoney(
                sale.SubTotal
                - sale.DiscountAmount
                + sale.LabourCharge
                + sale.VATAmount);

            sale.GrossProfit = RoundMoney(
                sale.SubTotal
                - sale.DiscountAmount
                + sale.LabourCharge
                - sale.CostOfGoodsSold);

            await _context.SaveChangesAsync(
                cancellationToken);

            await _invoiceSnapshotService.CaptureAsync(
                sale,
                isNewSale: false,
                cancellationToken: cancellationToken);

            await _context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }

        return await GetByIdAsync(
            id,
            cancellationToken);
    }   

    public async Task<bool> SetDeletedAsync(
        Guid id,
        bool isDeleted,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var sale = await _context.Sales
                .Include(x => x.SaleItems)
                .Include(x => x.Payments)
                .FirstOrDefaultAsync(
                    x => x.SaleId == id,
                    cancellationToken);

            if (sale is null)
                return false;

            if (sale.IsDeleted == isDeleted)
                return false;

            if (isDeleted && sale.Status != "Completed")
                throw new InvalidOperationException(
                    "Only completed sales can be deleted.");

            if (!isDeleted && sale.Status != "Cancelled")
                throw new InvalidOperationException(
                    "Only cancelled sales can be restored.");

            if (sale.Payments.Any())
                throw new InvalidOperationException(
                    "A sale with payments cannot be deleted or restored. Refund or reverse its payments first.");

            if (sale.SaleItems.Count == 0)
                throw new InvalidOperationException(
                    "The sale has no items.");

            var saleItemIds = sale.SaleItems
                .Select(x => x.SaleItemId)
                .ToArray();

            var allocations = await _context.SaleItemCostAllocations
                .Where(x => saleItemIds.Contains(x.SaleItemId))
                .ToListAsync(cancellationToken);

            if (allocations.Count == 0)
                throw new InvalidOperationException(
                    "The sale has no FIFO cost allocations. Inventory cannot be safely changed.");

            foreach (var item in sale.SaleItems)
            {
                var allocatedQuantity = allocations
                    .Where(x => x.SaleItemId == item.SaleItemId)
                    .Sum(x => x.QuantityAllocated);

                if (allocatedQuantity != item.Quantity)
                    throw new InvalidOperationException(
                        "FIFO allocation quantities do not match the sold quantities.");
            }

            if (allocations.Any(x =>
                    x.QuantityAllocated <= 0 ||
                    x.QuantityAllocated != decimal.Truncate(x.QuantityAllocated)))
            {
                throw new InvalidOperationException(
                    "Invalid FIFO allocation quantity.");
            }

            var lotIds = allocations
                .Select(x => x.InventoryLotId)
                .Distinct()
                .ToArray();

            var lots = await _context.InventoryLots
                .Where(x => lotIds.Contains(x.InventoryLotId))
                .ToDictionaryAsync(
                    x => x.InventoryLotId,
                    cancellationToken);

            var productIds = sale.SaleItems
                .Select(x => x.ProductId)
                .Distinct()
                .ToArray();

            var balances = await _context.StockBalances
                .Where(x => productIds.Contains(x.ProductId))
                .ToDictionaryAsync(
                    x => x.ProductId,
                    cancellationToken);

            foreach (var allocation in allocations)
            {
                if (!lots.TryGetValue(
                        allocation.InventoryLotId,
                        out var lot))
                {
                    throw new InvalidOperationException(
                        "An original FIFO inventory lot is missing.");
                }

                var item = sale.SaleItems.First(
                    x => x.SaleItemId == allocation.SaleItemId);

                if (lot.ProductId != item.ProductId)
                    throw new InvalidOperationException(
                        "FIFO allocation references an incorrect product lot.");
            }

            foreach (var item in sale.SaleItems)
            {
                if (!balances.TryGetValue(
                        item.ProductId,
                        out var balance))
                {
                    throw new InvalidOperationException(
                        "A stock balance is missing for a sale product.");
                }

                if (!isDeleted && balance.QuantityOnHand < item.Quantity)
                    throw new InvalidOperationException(
                        "There is insufficient stock to restore this sale.");
            }

            if (!isDeleted)
            {
                foreach (var allocation in allocations)
                {
                    var lot = lots[allocation.InventoryLotId];

                    if (lot.RemainingQuantity < (int)allocation.QuantityAllocated)
                        throw new InvalidOperationException(
                            "The original FIFO lots no longer have enough stock to restore this sale.");
                }
            }

            var now = DateTime.Now;

            foreach (var allocation in allocations)
            {
                var lot = lots[allocation.InventoryLotId];
                var quantity = (int)allocation.QuantityAllocated;

                if (isDeleted)
                {
                    lot.RemainingQuantity += quantity;
                    lot.IsExhausted = false;
                }
                else
                {
                    lot.RemainingQuantity -= quantity;
                    lot.IsExhausted = lot.RemainingQuantity == 0;
                }
            }

            foreach (var item in sale.SaleItems)
            {
                var balance = balances[item.ProductId];

                if (isDeleted)
                    balance.QuantityOnHand += item.Quantity;
                else
                    balance.QuantityOnHand -= item.Quantity;

                balance.LastMovementAt = now;
                balance.UpdatedAt = now;
            }

            foreach (var allocation in allocations)
            {
                var item = sale.SaleItems.First(
                    x => x.SaleItemId == allocation.SaleItemId);

                var quantity = (int)allocation.QuantityAllocated;

                _context.StockMovements.Add(new StockMovement
                {
                    StockMovementId = Guid.NewGuid(),
                    ProductId = item.ProductId,
                    InventoryLotId = allocation.InventoryLotId,

                    MovementType = isDeleted
                        ? "SaleCancellation"
                        : "SaleRestore",

                    QuantityIn = isDeleted ? quantity : 0,
                    QuantityOut = isDeleted ? 0 : quantity,

                    UnitCost = allocation.UnitCost,

                    ReferenceType = "Sale",
                    ReferenceId = sale.SaleId,

                    MovementDate = now,
                    Notes = sale.InvoiceNumber,
                    CreatedAt = now
                });
            }

            if (isDeleted)
            {
                var hasSnapshot = await _context
                    .SaleInvoiceSnapshots
                    .AnyAsync(
                        x => x.SaleId == sale.SaleId,
                        cancellationToken);

                if (!hasSnapshot)
                {
                    await _invoiceSnapshotService.CaptureAsync(
                        sale,
                        isNewSale: false,
                        cancellationToken: cancellationToken);
                }
            }

            sale.IsDeleted = isDeleted;

            sale.DeletedAt = isDeleted ? now : null;

            sale.Status = isDeleted
                ? "Cancelled"
                : "Completed";

            sale.UpdatedAt = now;

            await _context.SaveChangesAsync(
                cancellationToken);

            if (!isDeleted)
            {
                await _invoiceSnapshotService.CaptureAsync(
                    sale,
                    isNewSale: false,
                    cancellationToken: cancellationToken);

                await _context.SaveChangesAsync(
                    cancellationToken);
            }

            await transaction.CommitAsync(
                cancellationToken);

            return true;
        }
        catch
        {
            await transaction.RollbackAsync(
                System.Threading.CancellationToken.None);

            throw;
        }
    }

    private async Task ValidateCompanyVatInAsync(
        Sale sale,
        CancellationToken cancellationToken)
    {
        var requiresVatIn =
            sale.VATAmount > 0m ||
            sale.SaleItems.Any(x => x.VATRate > 0m);

        if (!requiresVatIn)
            return;

        var companies = await _context.CompanySettings
            .AsNoTracking()
            .Select(x => x.VATIN)
            .Take(2)
            .ToListAsync(cancellationToken);

        if (companies.Count > 1)
        {
            throw new InvalidOperationException(
                "Multiple company settings records exist.");
        }

        var vatin = companies.SingleOrDefault();

        if (string.IsNullOrWhiteSpace(vatin))
        {
            throw new InvalidOperationException(
                "Company VATIN is required before creating a taxable sale. " +
                "Please update the company settings.");
        }
    }

    private static decimal RoundMoney(decimal amount) =>
        Math.Round(amount, 3, MidpointRounding.AwayFromZero);
}
