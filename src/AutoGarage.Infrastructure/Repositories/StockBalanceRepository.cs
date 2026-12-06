
using AutoGarage.Application.Features.ProductLocations;
using AutoGarage.Application.Features.StockBalances;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class StockBalanceRepository
    : IStockBalanceRepository
{
    private readonly AutoGarageDbContext _context;

    public StockBalanceRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    private sealed class StockRow
    {
        public Guid ProductId { get; set; }

        public string ProductCode { get; set; } = string.Empty;

        public string ProductName { get; set; } = string.Empty;

        public Guid CategoryId { get; set; }

        public string? CategoryName { get; set; }

        public string? Brand { get; set; }

        public string Unit { get; set; } = string.Empty;

        public int AvailableStock { get; set; }

        public int MinimumStock { get; set; }

        public int RestockLevel { get; set; }

        public decimal SellingPrice { get; set; }

        public DateTime? LastMovementAt { get; set; }

        public int StatusPriority { get; set; }
    }

    private IQueryable<Product> BuildProductQuery()
    {
        return _context.Products
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.IsActive);
    }

    private IQueryable<StockRow> BuildStockQuery(
        IQueryable<Product> products)
    {
        var query =
            from product in products

            join balance in _context.StockBalances.AsNoTracking()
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

                CategoryId = product.CategoryId,

                CategoryName = product.Category != null
                    ? product.Category.CategoryName
                    : null,

                Brand = product.Brand,

                Unit = product.Unit,

                AvailableStock = availableStock,

                MinimumStock = product.MinimumStock,

                RestockLevel = product.RestockLevel,

                SellingPrice = product.SellingPrice,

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

    private IQueryable<Product> ApplyProductFilters(
        IQueryable<Product> products,
        string? search,
        Guid? categoryId,
        Guid? storeRoomId,
        Guid? storeRoomLocationId)
    {
        // Category filtering
        if (categoryId.HasValue)
        {
            products = products.Where(x =>
                x.CategoryId == categoryId.Value);
        }

        // Storage location filtering
        if (storeRoomId.HasValue ||
            storeRoomLocationId.HasValue)
        {
            products = products.Where(x =>
                x.ProductLocations.Any(p =>
                    p.StoreRoomLocation != null &&
                    p.StoreRoomLocation.IsActive &&
                    !p.StoreRoomLocation.IsDeleted &&
                    p.StoreRoomLocation.StoreRoom != null &&
                    p.StoreRoomLocation.StoreRoom.IsActive &&
                    !p.StoreRoomLocation.StoreRoom.IsDeleted &&

                    (!storeRoomId.HasValue ||
                     p.StoreRoomLocation.StoreRoomId ==
                     storeRoomId.Value) &&

                    (!storeRoomLocationId.HasValue ||
                     p.StoreRoomLocationId ==
                     storeRoomLocationId.Value)));
        }

        // Product and storage location search
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            products = products.Where(x =>
                x.ProductCode.Contains(term) ||

                x.ProductName.Contains(term) ||

                (x.Brand != null &&
                 x.Brand.Contains(term)) ||

                (x.Category != null &&
                 x.Category.CategoryName.Contains(term)) ||

                x.ProductBarcodes.Any(b =>
                    b.Barcode.Contains(term)) ||

                x.ProductLocations.Any(p =>
                    p.StoreRoomLocation != null &&
                    p.StoreRoomLocation.IsActive &&
                    !p.StoreRoomLocation.IsDeleted &&
                    p.StoreRoomLocation.StoreRoom != null &&
                    p.StoreRoomLocation.StoreRoom.IsActive &&
                    !p.StoreRoomLocation.StoreRoom.IsDeleted &&
                    (
                        p.StoreRoomLocation.LocationCode
                            .Contains(term) ||

                        p.StoreRoomLocation.StoreRoom.RoomName
                            .Contains(term) ||

                        (p.StoreRoomLocation.RackNumber != null &&
                         p.StoreRoomLocation.RackNumber
                             .Contains(term)) ||

                        (p.StoreRoomLocation.ShelfNumber != null &&
                         p.StoreRoomLocation.ShelfNumber
                             .Contains(term)) ||

                        (p.StoreRoomLocation.BinNumber != null &&
                         p.StoreRoomLocation.BinNumber
                             .Contains(term))
                    )));
        }

        return products;
    }

    private static IQueryable<StockRow> ApplyStockFilters(
        IQueryable<StockRow> query,
        string? stockStatus,
        bool lowStockOnly)
    {
        if (!string.IsNullOrWhiteSpace(stockStatus))
        {
            var priority = stockStatus.Trim().ToUpperInvariant()
                switch
            {
                "OUTOFSTOCK" => 0,
                "CRITICAL" => 1,
                "LOWSTOCK" => 2,
                "INSTOCK" => 3,

                _ => throw new ArgumentException(
                    "Invalid stock status.")
            };

            query = query.Where(x =>
                x.StatusPriority == priority);
        }

        if (lowStockOnly)
        {
            query = query.Where(x =>
                x.StatusPriority < 3);
        }

        return query;
    }

    private async Task<Dictionary<Guid, decimal>>
        GetInventoryValuesAsync(
            Guid[] productIds,
            CancellationToken cancellationToken)
    {
        if (productIds.Length == 0)
        {
            return new Dictionary<Guid, decimal>();
        }

        return await _context.InventoryLots
            .AsNoTracking()
            .Where(x =>
                productIds.Contains(x.ProductId) &&
                !x.IsExhausted &&
                x.RemainingQuantity > 0)
            .GroupBy(x => x.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,

                InventoryValue = g.Sum(x =>
                    x.RemainingQuantity * x.UnitCost)
            })
            .ToDictionaryAsync(
                x => x.ProductId,
                x => x.InventoryValue,
                cancellationToken);
    }

    private async Task<List<ProductLocationResponse>>
        GetLocationsAsync(
            Guid[] productIds,
            CancellationToken cancellationToken)
    {
        if (productIds.Length == 0)
        {
            return new List<ProductLocationResponse>();
        }

        return await _context.ProductLocations
            .AsNoTracking()
            .Where(x =>
                productIds.Contains(x.ProductId) &&
                x.StoreRoomLocation != null &&
                x.StoreRoomLocation.IsActive &&
                !x.StoreRoomLocation.IsDeleted &&
                x.StoreRoomLocation.StoreRoom != null &&
                x.StoreRoomLocation.StoreRoom.IsActive &&
                !x.StoreRoomLocation.StoreRoom.IsDeleted)

            .OrderBy(x => x.ProductId)

            .ThenByDescending(x => x.IsPrimary)

            .ThenBy(x =>
                x.StoreRoomLocation!.StoreRoom!.RoomName)

            .ThenBy(x =>
                x.StoreRoomLocation!.LocationCode)

            .ThenBy(x => x.ProductLocationId)

            .Select(x => new ProductLocationResponse
            {
                ProductLocationId = x.ProductLocationId,

                ProductId = x.ProductId,

                ProductCode = x.Product!.ProductCode,

                ProductName = x.Product.ProductName,

                StoreRoomId =
                    x.StoreRoomLocation!.StoreRoomId,

                RoomName =
                    x.StoreRoomLocation.StoreRoom!.RoomName,

                StoreRoomLocationId =
                    x.StoreRoomLocationId,

                LocationCode =
                    x.StoreRoomLocation.LocationCode,

                RackNumber =
                    x.StoreRoomLocation.RackNumber,

                ShelfNumber =
                    x.StoreRoomLocation.ShelfNumber,

                BinNumber =
                    x.StoreRoomLocation.BinNumber,

                LocationNotes =
                    x.StoreRoomLocation.LocationNotes,

                IsPrimary = x.IsPrimary,

                CreatedAt = x.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<List<StockBalanceResponse>>
        BuildResponsesAsync(
            IReadOnlyList<StockRow> rows,
            CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return new List<StockBalanceResponse>();
        }

        var productIds = rows
            .Select(x => x.ProductId)
            .Distinct()
            .ToArray();

        // Execute sequentially because the same
        // DbContext does not support parallel operations.

        var inventoryValues =
            await GetInventoryValuesAsync(
                productIds,
                cancellationToken);

        var locations =
            await GetLocationsAsync(
                productIds,
                cancellationToken);

        var locationLookup = locations
            .ToLookup(x => x.ProductId);

        return rows.Select(x =>
            new StockBalanceResponse
            {
                ProductId = x.ProductId,

                ProductCode = x.ProductCode,

                ProductName = x.ProductName,

                CategoryId = x.CategoryId,

                CategoryName = x.CategoryName,

                Brand = x.Brand,

                Unit = x.Unit,

                AvailableStock = x.AvailableStock,

                MinimumStock = x.MinimumStock,

                RestockLevel = x.RestockLevel,

                SellingPrice = x.SellingPrice,

                InventoryValue =
                    inventoryValues.TryGetValue(
                        x.ProductId,
                        out var inventoryValue)
                            ? inventoryValue
                            : 0m,

                LastMovementAt = x.LastMovementAt,

                StockStatus =
                    GetStockStatus(x.StatusPriority),

                Locations = locationLookup[x.ProductId]
                    .ToList()
            })
            .ToList();
    }

    public async Task<(
        IReadOnlyList<StockBalanceResponse> Items,
        int TotalCount)> GetAllAsync(
            string? search,
            Guid? categoryId,
            string? stockStatus,
            bool lowStockOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default,
            Guid? storeRoomId = null,
            Guid? storeRoomLocationId = null)
    {
        page = Math.Clamp(page, 1, 1_000_000);

        pageSize = Math.Clamp(pageSize, 1, 100);

        var products = BuildProductQuery();

        products = ApplyProductFilters(
            products,
            search,
            categoryId,
            storeRoomId,
            storeRoomLocationId);

        var query = BuildStockQuery(products);

        query = ApplyStockFilters(
            query,
            stockStatus,
            lowStockOnly);

        // Count only matching products.
        var totalCount = await query.CountAsync(
            cancellationToken);

        if (totalCount == 0)
        {
            return (
                Array.Empty<StockBalanceResponse>(),
                0);
        }

        // Retrieve only the requested page.
        var rows = await query
            .OrderBy(x => x.StatusPriority)
            .ThenBy(x => x.AvailableStock)
            .ThenBy(x => x.ProductName)
            .ThenBy(x => x.ProductId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        // Load FIFO values and locations only
        // for products in the current page.
        var items = await BuildResponsesAsync(
            rows,
            cancellationToken);

        return (items, totalCount);
    }

    public async Task<StockBalanceResponse?>
        GetByProductIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
    {
        var products = BuildProductQuery()
            .Where(x => x.ProductId == productId);

        var row = await BuildStockQuery(products)
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var items = await BuildResponsesAsync(
            new[] { row },
            cancellationToken);

        return items[0];
    }
}
