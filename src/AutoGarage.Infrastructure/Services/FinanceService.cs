using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Application.Features.Finance;

public sealed class FinanceService : IFinanceService
{
    private readonly IFinanceRepository _repository;

    private const int MaxReportDays = 3660;

    private const int MaxDailyTrendDays = 366;

    private static readonly TimeSpan OmanOffset =
        TimeSpan.FromHours(4);

    public FinanceService(IFinanceRepository repository)
    {
        _repository = repository;
    }

    public Task<FinanceSummaryResponse> GetSummaryAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        var (fromDate, toDate) = ValidateDateRange(request);

        return _repository.GetSummaryAsync(
            fromDate,
            toDate,
            cancellationToken);
    }

    public Task<ProfitLossResponse> GetProfitLossAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        var (fromDate, toDate) = ValidateDateRange(request);

        return _repository.GetProfitLossAsync(
            fromDate,
            toDate,
            cancellationToken);
    }

    public Task<ProfitTrendResponse> GetProfitTrendAsync(
        FinanceDateRangeRequest request,
        string? groupBy,
        CancellationToken cancellationToken = default)
    {
        var (fromDate, toDate) = ValidateDateRange(request);

        var grouping = NormalizeGrouping(groupBy);

        var totalDays =
            toDate.DayNumber - fromDate.DayNumber + 1;

        if (grouping == "Daily" &&
            totalDays > MaxDailyTrendDays)
        {
            throw new ArgumentException(
                "Daily profit trend supports a maximum " +
                "of 366 days. Use Monthly grouping " +
                "for longer periods.");
        }

        return _repository.GetProfitTrendAsync(
            fromDate,
            toDate,
            grouping,
            cancellationToken);
    }

    public Task<CashFlowResponse> GetCashFlowAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        var (fromDate, toDate) = ValidateDateRange(request);

        return _repository.GetCashFlowAsync(
            fromDate,
            toDate,
            cancellationToken);
    }

    public Task<VatSummaryResponse> GetVatSummaryAsync(
        FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        var (fromDate, toDate) = ValidateDateRange(request);

        return _repository.GetVatSummaryAsync(
            fromDate,
            toDate,
            cancellationToken);
    }

    public Task<FinancialPositionResponse>
        GetFinancialPositionAsync(
            CancellationToken cancellationToken = default)
    {
        return _repository.GetFinancialPositionAsync(
            cancellationToken);
    }

    private static (DateOnly FromDate, DateOnly ToDate)
        ValidateDateRange(FinanceDateRangeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var today = DateOnly.FromDateTime(
            DateTimeOffset.UtcNow
                .ToOffset(OmanOffset)
                .DateTime);

        var toDate = request.ToDate ?? today;

        var fromDate = request.FromDate
            ?? new DateOnly(
                toDate.Year,
                toDate.Month,
                1);

        if (fromDate == DateOnly.MinValue ||
            toDate == DateOnly.MinValue)
        {
            throw new ArgumentException(
                "Provide valid report dates.");
        }

        if (fromDate > toDate)
        {
            throw new ArgumentException(
                "From date cannot be later than To date.");
        }

        if (toDate > today)
        {
            throw new ArgumentException(
                "Report dates cannot be in the future.");
        }

        var totalDays =
            toDate.DayNumber - fromDate.DayNumber + 1;

        if (totalDays > MaxReportDays)
        {
            throw new ArgumentException(
                "The report date range cannot exceed " +
                "3660 days.");
        }

        return (fromDate, toDate);
    }

    private static string NormalizeGrouping(string? groupBy)
    {
        if (string.IsNullOrWhiteSpace(groupBy))
            return "Daily";

        return groupBy.Trim().ToUpperInvariant() switch
        {
            "DAILY" => "Daily",

            "MONTHLY" => "Monthly",

            _ => throw new ArgumentException(
                "GroupBy must be Daily or Monthly.")
        };
    }
}