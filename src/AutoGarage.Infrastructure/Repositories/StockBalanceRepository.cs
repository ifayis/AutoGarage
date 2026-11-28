
using AutoGarage.Application.Features.StockBalances;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class StockBalanceRepository
    : IStockBalanceRepository
{
    private readonly AutoGarageDbContext _context;

    public StockBalanceRepository(AutoGarageDbContext context)
    {
        _context = context;
    }

    private IQueryable<StockBalanceResponse> BuildQuery()
    {
        return _context.Products
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.IsActive)
            .Select(x => new StockBalanceResponse
            {
                ProductId = x.ProductId,
                ProductCode = x.ProductCode,
                ProductName = x.ProductName,
                CategoryId = x.CategoryId,

                CategoryName = x.Category != null
                    ? x.Category.CategoryName
                    : null,

                CarCompany = x.CarCompany,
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

                    : "InStock"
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
            CancellationToken cancellationToken = default)
    {
        var query = BuildQuery();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.ProductCode.Contains(term) ||
                x.ProductName.Contains(term) ||
                (x.CarCompany != null &&
                 x.CarCompany.Contains(term)) ||
                (x.CategoryName != null &&
                 x.CategoryName.Contains(term)));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(x =>
                x.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(stockStatus))
        {
            query = query.Where(x =>
                x.StockStatus == stockStatus);
        }

        if (lowStockOnly)
        {
            query = query.Where(x =>
                x.StockStatus != "InStock");
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var items = await query
            .OrderBy(x => x.StockStatus == "OutOfStock" ? 0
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

    public async Task<StockBalanceResponse?> GetByProductIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        return await BuildQuery()
            .FirstOrDefaultAsync(
                x => x.ProductId == productId,
                cancellationToken);
    }
}
