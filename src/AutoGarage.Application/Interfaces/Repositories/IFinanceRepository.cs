using AutoGarage.Application.Features.Finance;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IFinanceRepository
{
    Task<FinanceSummaryResponse> GetSummaryAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    Task<ProfitLossResponse> GetProfitLossAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    Task<ProfitTrendResponse> GetProfitTrendAsync(
        DateOnly fromDate,
        DateOnly toDate,
        string groupBy,
        CancellationToken cancellationToken = default);

    Task<CashFlowResponse> GetCashFlowAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    Task<VatSummaryResponse> GetVatSummaryAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    Task<FinancialPositionResponse> GetFinancialPositionAsync(
        CancellationToken cancellationToken = default);
}