using AutoGarage.Application.Features.Dashboard;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IDashboardRepository
{
    Task<DashboardSummaryResponse> GetSummaryAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    Task<DashboardInventoryResponse> GetInventorySummaryAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DashboardStockAlertResponse>>
        GetStockAlertsAsync(
            string? stockStatus,
            int limit,
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DashboardTopProductResponse>>
        GetTopProductsAsync(
            DateOnly fromDate,
            DateOnly toDate,
            string sortBy,
            int limit,
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DashboardRecentSaleResponse>>
        GetRecentSalesAsync(
            int limit,
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DashboardRecentPurchaseResponse>>
        GetRecentPurchasesAsync(
            int limit,
            CancellationToken cancellationToken = default);
}