
using AutoGarage.Application.Features.StockBalances;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IStockBalanceRepository
{
    Task<(
        IReadOnlyList<StockBalanceResponse> Items,
        int TotalCount)> GetAllAsync(
            string? search,
            Guid? categoryId,
            string? stockStatus,
            bool lowStockOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);

    Task<StockBalanceResponse?> GetByProductIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default);
}
