
using AutoGarage.Application.Features.StockBalances;

namespace AutoGarage.Application.Interfaces.Services;

public interface IStockBalanceService
{
    Task<StockBalancePagedResponse> GetAllAsync(
        string? search,
        Guid? categoryId,
        string? stockStatus,
        bool lowStockOnly,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default,
        Guid? storeRoomId = null,
        Guid? storeRoomLocationId = null);

    Task<StockBalanceResponse?> GetByProductIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default);
}
