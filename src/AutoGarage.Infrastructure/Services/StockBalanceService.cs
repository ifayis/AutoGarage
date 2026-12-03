
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Application.Features.StockBalances;

public sealed class StockBalanceService : IStockBalanceService
{
    private readonly IStockBalanceRepository _repository;

    public StockBalanceService(
        IStockBalanceRepository repository)
    {
        _repository = repository;
    }

    private static readonly string[] ValidStatuses =
    {
        "OutOfStock",
        "Critical",
        "LowStock",
        "InStock"
    };

    public async Task<StockBalancePagedResponse> GetAllAsync(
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
        if (categoryId == Guid.Empty)
        {
            throw new ArgumentException(
                "Category ID cannot be empty.");
        }

        if (storeRoomId == Guid.Empty)
        {
            throw new ArgumentException(
                "Store room ID cannot be empty.");
        }

        if (storeRoomLocationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Store room location ID cannot be empty.");
        }

        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        if (!string.IsNullOrWhiteSpace(stockStatus))
        {
            var normalizedStatus = ValidStatuses
                .FirstOrDefault(x =>
                    string.Equals(
                        x,
                        stockStatus.Trim(),
                        StringComparison.OrdinalIgnoreCase));

            if (normalizedStatus is null)
            {
                throw new ArgumentException(
                    "Invalid stock status. Allowed values: " +
                    "OutOfStock, Critical, LowStock, InStock.");
            }

            stockStatus = normalizedStatus;
        }
        else
        {
            stockStatus = null;
        }

        if (lowStockOnly && stockStatus == "InStock")
        {
            throw new ArgumentException(
                "InStock cannot be combined with low-stock filtering.");
        }

        search = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim();

        var result = await _repository.GetAllAsync(
            search,
            categoryId,
            stockStatus,
            lowStockOnly,
            page,
            pageSize,
            cancellationToken,
            storeRoomId,
            storeRoomLocationId);

        return new StockBalancePagedResponse
        {
            Items = result.Items.ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task<StockBalanceResponse?>
        GetByProductIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
    {
        if (productId == Guid.Empty)
        {
            throw new ArgumentException(
                "Product ID cannot be empty.");
        }

        return await _repository.GetByProductIdAsync(
            productId,
            cancellationToken);
    }
}
