using AutoGarage.Application.Features.Dashboard;
using AutoGarage.Application.Features.Finance;

namespace AutoGarage.Application.Interfaces.Services;

public interface IDashboardService
{
    Task<DashboardSummaryResponse> GetSummaryAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default);

    Task<ProfitTrendResponse> GetTrendsAsync(
        FinanceDateRangeRequest request,
        string? groupBy,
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
            FinanceDateRangeRequest request,
            string? sortBy,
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