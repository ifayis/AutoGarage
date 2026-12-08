using AutoGarage.Application.Features.Finance;

namespace AutoGarage.Application.Interfaces.Services;

public interface IFinanceService
{
    Task<FinanceSummaryResponse> GetSummaryAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default);

    Task<ProfitLossResponse> GetProfitLossAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default);

    Task<ProfitTrendResponse> GetProfitTrendAsync(
        FinanceDateRangeRequest request,
        string? groupBy,
        CancellationToken cancellationToken = default);

    Task<CashFlowResponse> GetCashFlowAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default);

    Task<VatSummaryResponse> GetVatSummaryAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default);

    Task<FinancialPositionResponse> GetFinancialPositionAsync(
        CancellationToken cancellationToken = default);
}