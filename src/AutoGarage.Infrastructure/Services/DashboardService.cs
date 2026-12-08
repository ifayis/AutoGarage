using AutoGarage.Application.Features.Finance;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Application.Features.Dashboard;

public sealed class DashboardService : IDashboardService
{
    private readonly IDashboardRepository _dashboardRepository;

    private readonly IFinanceService _financeService;

    public DashboardService(
        IDashboardRepository dashboardRepository,
        IFinanceService financeService)
    {
        _dashboardRepository = dashboardRepository;

        _financeService = financeService;
    }

    // =====================================================
    // DASHBOARD SUMMARY
    // =====================================================

    public async Task<DashboardSummaryResponse> GetSummaryAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedRequest = NormalizeDateRange(request);

        // Reuse existing Finance calculations.

        var finance = await _financeService.GetSummaryAsync(
            normalizedRequest,
            cancellationToken);

        // Use the dates returned by Finance to ensure
        // that Dashboard statistics use the same period.

        var summary = await _dashboardRepository.GetSummaryAsync(
            finance.FromDate,
            finance.ToDate,
            cancellationToken);

        var inventory =
            await _dashboardRepository.GetInventorySummaryAsync(
                cancellationToken);

        summary.Finance = finance;

        summary.Inventory = inventory;

        summary.CurrencyCode = finance.CurrencyCode;

        summary.GeneratedAtUtc = DateTime.UtcNow;

        return summary;
    }

    // =====================================================
    // SALES AND PROFIT TRENDS
    // =====================================================

    public async Task<ProfitTrendResponse> GetTrendsAsync(
        FinanceDateRangeRequest request,
        string? groupBy,
        CancellationToken cancellationToken = default)
    {
        var normalizedRequest = NormalizeDateRange(request);

        var normalizedGroupBy =
            string.IsNullOrWhiteSpace(groupBy)
                ? "Daily"
                : groupBy.Trim().ToUpperInvariant() switch
                {
                    "DAILY" => "Daily",

                    "MONTHLY" => "Monthly",

                    _ => throw new ArgumentException(
                        "GroupBy must be Daily or Monthly.")
                };

        return await _financeService.GetProfitTrendAsync(
            normalizedRequest,
            normalizedGroupBy,
            cancellationToken);
    }

    // =====================================================
    // INVENTORY SUMMARY
    // =====================================================

    public async Task<DashboardInventoryResponse>
        GetInventorySummaryAsync(
            CancellationToken cancellationToken = default)
    {
        return await
            _dashboardRepository.GetInventorySummaryAsync(
                cancellationToken);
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
        limit = Math.Clamp(limit, 1, 100);

        string? normalizedStatus = null;

        if (!string.IsNullOrWhiteSpace(stockStatus))
        {
            normalizedStatus = stockStatus
                .Trim()
                .ToUpperInvariant() switch
            {
                "OUTOFSTOCK" => "OutOfStock",

                "CRITICAL" => "Critical",

                "LOWSTOCK" => "LowStock",

                _ => throw new ArgumentException(
                    "StockStatus must be OutOfStock, " +
                    "Critical or LowStock.")
            };
        }

        return await _dashboardRepository.GetStockAlertsAsync(
            normalizedStatus,
            limit,
            cancellationToken);
    }

    // =====================================================
    // TOP PRODUCTS
    // =====================================================

    public async Task<IReadOnlyList<DashboardTopProductResponse>>
        GetTopProductsAsync(
            FinanceDateRangeRequest request,
            string? sortBy,
            int limit,
            CancellationToken cancellationToken = default)
    {
        var normalizedRequest = NormalizeDateRange(request);

        limit = Math.Clamp(limit, 1, 100);

        var normalizedSortBy =
            string.IsNullOrWhiteSpace(sortBy)
                ? "Quantity"
                : sortBy.Trim().ToUpperInvariant() switch
                {
                    "QUANTITY" => "Quantity",

                    "REVENUE" => "Revenue",

                    "PROFIT" => "Profit",

                    _ => throw new ArgumentException(
                        "SortBy must be Quantity, " +
                        "Revenue or Profit.")
                };

        return await _dashboardRepository.GetTopProductsAsync(
            normalizedRequest.FromDate!.Value,
            normalizedRequest.ToDate!.Value,
            normalizedSortBy,
            limit,
            cancellationToken);
    }

    // =====================================================
    // RECENT SALES
    // =====================================================

    public async Task<IReadOnlyList<DashboardRecentSaleResponse>>
        GetRecentSalesAsync(
            int limit,
            CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 100);

        return await _dashboardRepository.GetRecentSalesAsync(
            limit,
            cancellationToken);
    }

    // =====================================================
    // RECENT PURCHASES
    // =====================================================

    public async Task<IReadOnlyList<DashboardRecentPurchaseResponse>>
        GetRecentPurchasesAsync(
            int limit,
            CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 100);

        return await
            _dashboardRepository.GetRecentPurchasesAsync(
                limit,
                cancellationToken);
    }

    // =====================================================
    // DATE RANGE NORMALIZATION
    // =====================================================

    private static FinanceDateRangeRequest NormalizeDateRange(
        FinanceDateRangeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Oman business date (UTC +04:00).

        var today = DateOnly.FromDateTime(
            DateTimeOffset.UtcNow
                .ToOffset(TimeSpan.FromHours(4))
                .DateTime);

        var toDate = request.ToDate ?? today;

        var fromDate = request.FromDate ??
            new DateOnly(toDate.Year, toDate.Month, 1);

        if (fromDate > toDate)
        {
            throw new ArgumentException(
                "FromDate cannot be greater than ToDate.");
        }

        if (toDate > today)
        {
            throw new ArgumentException(
                "ToDate cannot be a future date.");
        }

        if (toDate == DateOnly.MaxValue)
        {
            throw new ArgumentException(
                "Invalid ToDate.");
        }

        return new FinanceDateRangeRequest
        {
            FromDate = fromDate,

            ToDate = toDate
        };
    }
}