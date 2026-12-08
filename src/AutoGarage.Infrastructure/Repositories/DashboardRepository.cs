using AutoGarage.Application.Features.Dashboard;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class DashboardRepository : IDashboardRepository
{
    private readonly AutoGarageDbContext _context;

    public DashboardRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    // =====================================================
    // PRIVATE STOCK PROJECTION
    // =====================================================

    private sealed class StockRow
    {
        public Guid ProductId { get; set; }

        public string ProductCode { get; set; } = string.Empty;

        public string ProductName { get; set; } = string.Empty;

        public string? CategoryName { get; set; }

        public string? Brand { get; set; }

        public string Unit { get; set; } = string.Empty;

        public int AvailableStock { get; set; }

        public int MinimumStock { get; set; }

        public int RestockLevel { get; set; }

        public DateTime? LastMovementAt { get; set; }

        public int StatusPriority { get; set; }
    }

    // =====================================================
    // BUILD STOCK QUERY
    // =====================================================

    private IQueryable<StockRow> BuildStockQuery()
    {
        var query =
            from product in _context.Products
                .AsNoTracking()
                .Where(x => !x.IsDeleted && x.IsActive)

            join balance in _context.StockBalances
                .AsNoTracking()

                on product.ProductId equals balance.ProductId
                into balances

            from balance in balances.DefaultIfEmpty()

            let availableStock = balance == null
                ? 0
                : balance.QuantityOnHand

            select new StockRow
            {
                ProductId = product.ProductId,

                ProductCode = product.ProductCode,

                ProductName = product.ProductName,

                CategoryName = product.Category != null
                    ? product.Category.CategoryName
                    : null,

                Brand = product.Brand,

                Unit = product.Unit,

                AvailableStock = availableStock,

                MinimumStock = product.MinimumStock,

                RestockLevel = product.RestockLevel,

                LastMovementAt = balance == null
                    ? (DateTime?)null
                    : balance.LastMovementAt,

                StatusPriority =
                    availableStock <= 0
                        ? 0
                    : availableStock <= product.MinimumStock
                        ? 1
                    : availableStock <= product.RestockLevel
                        ? 2
                    : 3
            };

        return query;
    }

    // =====================================================
    // STOCK STATUS
    // =====================================================

    private static string GetStockStatus(int priority)
    {
        return priority switch
        {
            0 => "OutOfStock",
            1 => "Critical",
            2 => "LowStock",
            3 => "InStock",

            _ => throw new InvalidOperationException(
                "Invalid stock status priority.")
        };
    }

    // =====================================================
    // DASHBOARD SUMMARY
    // =====================================================

    public async Task<DashboardSummaryResponse> GetSummaryAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        var startDate = fromDate.ToDateTime(
            TimeOnly.MinValue);

        var endDateExclusive = toDate
            .AddDays(1)
            .ToDateTime(TimeOnly.MinValue);

        // Sales statistics

        var sales = await _context.Sales
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Completed" &&
                x.SaleDate >= startDate &&
                x.SaleDate < endDateExclusive)

            .GroupBy(x => 1)

            .Select(g => new
            {
                TotalSales = g.Count(),

                TotalAmount = g.Sum(x => x.GrandTotal)
            })

            .FirstOrDefaultAsync(cancellationToken);

        // Purchase statistics

        var purchases = await _context.Purchases
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Received" &&
                x.PurchaseDate >= startDate &&
                x.PurchaseDate < endDateExclusive)

            .GroupBy(x => 1)

            .Select(g => new
            {
                TotalPurchases = g.Count(),

                TotalAmount = g.Sum(x => x.GrandTotal)
            })

            .FirstOrDefaultAsync(cancellationToken);

        // Expense count

        var totalExpenses = await _context.Expenses
            .AsNoTracking()
            .CountAsync(x =>
                !x.IsDeleted &&
                x.ExpenseDate >= startDate &&
                x.ExpenseDate < endDateExclusive,
                cancellationToken);

        // Active customers

        var activeCustomers = await _context.Customers
            .AsNoTracking()
            .CountAsync(x =>
                !x.IsDeleted && x.IsActive,
                cancellationToken);

        // Active suppliers

        var activeSuppliers = await _context.Suppliers
            .AsNoTracking()
            .CountAsync(x =>
                !x.IsDeleted && x.IsActive,
                cancellationToken);

        return new DashboardSummaryResponse
        {
            FromDate = fromDate,

            ToDate = toDate,

            CurrencyCode = "OMR",

            GeneratedAtUtc = DateTime.UtcNow,

            TotalSales = sales?.TotalSales ?? 0,

            TotalSalesAmount = sales?.TotalAmount ?? 0m,

            TotalPurchases =
                purchases?.TotalPurchases ?? 0,

            TotalPurchaseAmount =
                purchases?.TotalAmount ?? 0m,

            TotalExpenses = totalExpenses,

            ActiveCustomers = activeCustomers,

            ActiveSuppliers = activeSuppliers
        };
    }

    // =====================================================
    // INVENTORY SUMMARY
    // =====================================================

    public async Task<DashboardInventoryResponse>
        GetInventorySummaryAsync(
            CancellationToken cancellationToken = default)
    {
        var stock = await BuildStockQuery()

            .GroupBy(x => 1)

            .Select(g => new
            {
                TotalActiveProducts = g.Count(),

                InStockProducts = g.Count(x =>
                    x.StatusPriority == 3),

                LowStockProducts = g.Count(x =>
                    x.StatusPriority == 2),

                CriticalStockProducts = g.Count(x =>
                    x.StatusPriority == 1),

                OutOfStockProducts = g.Count(x =>
                    x.StatusPriority == 0),

                TotalAvailableQuantity = g.Sum(x =>
                    (long)x.AvailableStock)
            })

            .FirstOrDefaultAsync(cancellationToken);

        // FIFO inventory value for active products

        var inventoryValue = await
            (
                from lot in _context.InventoryLots
                    .AsNoTracking()

                join product in _context.Products
                    .AsNoTracking()

                    on lot.ProductId equals product.ProductId

                where !product.IsDeleted &&
                      product.IsActive &&
                      !lot.IsExhausted &&
                      lot.RemainingQuantity > 0

                select (decimal?)(
                    lot.RemainingQuantity * lot.UnitCost)
            )
            .SumAsync(cancellationToken) ?? 0m;

        return new DashboardInventoryResponse
        {
            CurrencyCode = "OMR",

            TotalActiveProducts =
                stock?.TotalActiveProducts ?? 0,

            InStockProducts =
                stock?.InStockProducts ?? 0,

            LowStockProducts =
                stock?.LowStockProducts ?? 0,

            CriticalStockProducts =
                stock?.CriticalStockProducts ?? 0,

            OutOfStockProducts =
                stock?.OutOfStockProducts ?? 0,

            TotalAvailableQuantity =
                stock?.TotalAvailableQuantity ?? 0L,

            InventoryValue = inventoryValue
        };
    }

    // =====================================================
    // STOCK ALERTS
    // =====================================================

    public async Task<IReadOnlyList<DashboardStockAlertResponse>>
        GetStockAlertsAsync(
            string? stockStatus,
            int limit,
            CancellationToken cancellationToken = default)
    {
        var query = BuildStockQuery()
            .Where(x => x.StatusPriority < 3);

        if (!string.IsNullOrWhiteSpace(stockStatus))
        {
            var priority = stockStatus
                .Trim()
                .ToUpperInvariant() switch
            {
                "OUTOFSTOCK" => 0,
                "CRITICAL" => 1,
                "LOWSTOCK" => 2,

                _ => throw new ArgumentException(
                    "Invalid stock alert status.")
            };

            query = query.Where(x =>
                x.StatusPriority == priority);
        }

        var rows = await query

            .OrderBy(x => x.StatusPriority)

            .ThenBy(x => x.AvailableStock)

            .ThenBy(x => x.ProductName)

            .ThenBy(x => x.ProductId)

            .Take(limit)

            .ToListAsync(cancellationToken);

        return rows.Select(x =>
            new DashboardStockAlertResponse
            {
                ProductId = x.ProductId,

                ProductCode = x.ProductCode,

                ProductName = x.ProductName,

                CategoryName = x.CategoryName,

                Brand = x.Brand,

                Unit = x.Unit,

                AvailableStock = x.AvailableStock,

                MinimumStock = x.MinimumStock,

                RestockLevel = x.RestockLevel,

                StockStatus =
                    GetStockStatus(x.StatusPriority),

                LastMovementAt = x.LastMovementAt
            })
            .ToList();
    }

    // =====================================================
    // TOP SELLING PRODUCTS
    // =====================================================

    public async Task<IReadOnlyList<DashboardTopProductResponse>>
        GetTopProductsAsync(
            DateOnly fromDate,
            DateOnly toDate,
            string sortBy,
            int limit,
            CancellationToken cancellationToken = default)
    {
        var startDate = fromDate.ToDateTime(
            TimeOnly.MinValue);

        var endDateExclusive = toDate
            .AddDays(1)
            .ToDateTime(TimeOnly.MinValue);

        var query =
            from item in _context.SaleItems
                .AsNoTracking()

            join sale in _context.Sales
                .AsNoTracking()

                on item.SaleId equals sale.SaleId

            join product in _context.Products
                .AsNoTracking()

                on item.ProductId equals product.ProductId

            where !sale.IsDeleted &&
                  sale.Status == "Completed" &&
                  sale.SaleDate >= startDate &&
                  sale.SaleDate < endDateExclusive

            group item by new
            {
                product.ProductId,
                product.ProductCode,
                product.ProductName,
                product.Brand,
                product.Unit
            }
            into g

            select new
            {
                g.Key.ProductId,

                g.Key.ProductCode,

                g.Key.ProductName,

                g.Key.Brand,

                g.Key.Unit,

                QuantitySold = g.Sum(x =>
                    (long)x.Quantity),

                TotalSales = g
                    .Select(x => x.SaleId)
                    .Distinct()
                    .Count(),

                NetSalesRevenue = g.Sum(x =>
                    x.Quantity * x.UnitSellingPrice
                    - x.DiscountAmount),

                VATAmount = g.Sum(x => x.VATAmount),

                CostOfGoodsSold = g.Sum(x =>
                    x.CostOfGoodsSold),

                GrossProfit = g.Sum(x => x.GrossProfit)
            };

        var orderedQuery = sortBy switch
        {
            "Revenue" => query
                .OrderByDescending(x => x.NetSalesRevenue),

            "Profit" => query
                .OrderByDescending(x => x.GrossProfit),

            "Quantity" => query
                .OrderByDescending(x => x.QuantitySold),

            _ => throw new ArgumentException(
                "Invalid top product sort option.")
        };

        return await orderedQuery

            .ThenBy(x => x.ProductName)

            .ThenBy(x => x.ProductId)

            .Take(limit)

            .Select(x => new DashboardTopProductResponse
            {
                ProductId = x.ProductId,

                ProductCode = x.ProductCode,

                ProductName = x.ProductName,

                Brand = x.Brand,

                Unit = x.Unit,

                QuantitySold = x.QuantitySold,

                TotalSales = x.TotalSales,

                NetSalesRevenue = x.NetSalesRevenue,

                VATAmount = x.VATAmount,

                CostOfGoodsSold = x.CostOfGoodsSold
            })

            .ToListAsync(cancellationToken);
    }

    // =====================================================
    // RECENT SALES
    // =====================================================

    public async Task<IReadOnlyList<DashboardRecentSaleResponse>>
        GetRecentSalesAsync(
            int limit,
            CancellationToken cancellationToken = default)
    {
        return await _context.Sales
            .AsNoTracking()

            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Completed")

            .OrderByDescending(x => x.SaleDate)

            .ThenByDescending(x => x.CreatedAt)

            .ThenByDescending(x => x.SaleId)

            .Take(limit)

            .Select(x => new DashboardRecentSaleResponse
            {
                SaleId = x.SaleId,

                InvoiceNumber = x.InvoiceNumber,

                CustomerId = x.CustomerId,

                CustomerName = x.Customer != null
                    ? x.Customer.CustomerName
                    : null,

                SaleDate = x.SaleDate,

                CurrencyCode = x.CurrencyCode,

                GrandTotal = x.GrandTotal,

                AmountPaid = x.Payments
                    .Sum(p => (decimal?)p.Amount) ?? 0m,

                Status = x.Status
            })

            .ToListAsync(cancellationToken);
    }

    // =====================================================
    // RECENT PURCHASES
    // =====================================================

    public async Task<IReadOnlyList<DashboardRecentPurchaseResponse>>
        GetRecentPurchasesAsync(
            int limit,
            CancellationToken cancellationToken = default)
    {
        return await _context.Purchases
            .AsNoTracking()

            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Received")

            .OrderByDescending(x => x.PurchaseDate)

            .ThenByDescending(x => x.CreatedAt)

            .ThenByDescending(x => x.PurchaseId)

            .Take(limit)

            .Select(x => new DashboardRecentPurchaseResponse
            {
                PurchaseId = x.PurchaseId,

                PurchaseNumber = x.PurchaseNumber,

                SupplierId = x.SupplierId,

                SupplierName = x.Supplier != null
                    ? x.Supplier.CompanyName
                    : string.Empty,

                PurchaseDate = x.PurchaseDate,

                CurrencyCode = x.CurrencyCode,

                GrandTotal = x.GrandTotal,

                AmountPaid = x.Payments
                    .Sum(p => (decimal?)p.Amount) ?? 0m,

                Status = x.Status
            })

            .ToListAsync(cancellationToken);
    }
}