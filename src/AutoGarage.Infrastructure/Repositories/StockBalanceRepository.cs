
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

    private IQueryable<Product> BuildProductQuery()
    {
        return _context.Products
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.IsActive);
    }

    private static IQueryable<StockBalanceResponse> BuildQuery(
        IQueryable<Product> products)
    {
        return products.Select(x => new StockBalanceResponse
        {
            ProductId = x.ProductId,
            ProductCode = x.ProductCode,
            ProductName = x.ProductName,
            CategoryId = x.CategoryId,

            CategoryName = x.Category != null
                ? x.Category.CategoryName
                : null,

            Brand = x.Brand,
            Unit = x.Unit,

            AvailableStock = x.StockBalances
                .Sum(s => (int?)s.QuantityOnHand) ?? 0,

            MinimumStock = x.MinimumStock,
            RestockLevel = x.RestockLevel,
            SellingPrice = x.SellingPrice,

            InventoryValue = x.InventoryLots
                .Where(l =>
                    !l.IsExhausted &&
                    l.RemainingQuantity > 0)
                .Sum(l => (decimal?)(
                    l.RemainingQuantity * l.UnitCost)) ?? 0m,

            LastMovementAt = x.StockBalances
                .Max(s => s.LastMovementAt),

            StockStatus =
                (x.StockBalances.Sum(
                    s => (int?)s.QuantityOnHand) ?? 0) <= 0
                    ? "OutOfStock"

                : (x.StockBalances.Sum(
                    s => (int?)s.QuantityOnHand) ?? 0)
                    <= x.MinimumStock
                    ? "Critical"

                : (x.StockBalances.Sum(
                    s => (int?)s.QuantityOnHand) ?? 0)
                    <= x.RestockLevel
                    ? "LowStock"

                : "InStock",

            Locations = x.ProductLocations
                .Where(p =>
                    p.StoreRoomLocation != null &&
                    p.StoreRoomLocation.IsActive &&
                    !p.StoreRoomLocation.IsDeleted &&
                    p.StoreRoomLocation.StoreRoom != null &&
                    p.StoreRoomLocation.StoreRoom.IsActive &&
                    !p.StoreRoomLocation.StoreRoom.IsDeleted)
                .OrderByDescending(p => p.IsPrimary)
                .ThenBy(p =>
                    p.StoreRoomLocation!.StoreRoom!.RoomName)
                .ThenBy(p =>
                    p.StoreRoomLocation!.LocationCode)
                .ThenBy(p => p.ProductLocationId)
                .Select(p => new ProductLocationResponse
                {
                    ProductLocationId = p.ProductLocationId,

                    ProductId = x.ProductId,
                    ProductCode = x.ProductCode,
                    ProductName = x.ProductName,

                    StoreRoomId =
                        p.StoreRoomLocation!.StoreRoomId,

                    RoomName =
                        p.StoreRoomLocation.StoreRoom!.RoomName,

                    StoreRoomLocationId =
                        p.StoreRoomLocationId,

                    LocationCode =
                        p.StoreRoomLocation.LocationCode,

                    RackNumber =
                        p.StoreRoomLocation.RackNumber,

                    ShelfNumber =
                        p.StoreRoomLocation.ShelfNumber,

                    BinNumber =
                        p.StoreRoomLocation.BinNumber,

                    LocationNotes =
                        p.StoreRoomLocation.LocationNotes,

                    IsPrimary = p.IsPrimary,
                    CreatedAt = p.CreatedAt
                })
                .ToList()
        });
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

        var query = BuildQuery(products);

        // Stock status filtering
        if (!string.IsNullOrWhiteSpace(stockStatus))
        {
            query = query.Where(x =>
                x.StockStatus == stockStatus);
        }

        // Low-stock filtering
        if (lowStockOnly)
        {
            query = query.Where(x =>
                x.StockStatus != "InStock");
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var items = await query
            .OrderBy(x =>
                x.StockStatus == "OutOfStock" ? 0
                : x.StockStatus == "Critical" ? 1
                : x.StockStatus == "LowStock" ? 2
                : 3)
            .ThenBy(x => x.AvailableStock)
            .ThenBy(x => x.ProductName)
            .ThenBy(x => x.ProductId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<StockBalanceResponse?>
        GetByProductIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
    {
        var products = BuildProductQuery()
            .Where(x => x.ProductId == productId);

        return await BuildQuery(products)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
