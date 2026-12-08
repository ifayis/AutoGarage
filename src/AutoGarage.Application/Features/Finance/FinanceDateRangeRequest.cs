namespace AutoGarage.Application.Features.Finance;

public sealed class FinanceDateRangeRequest
{
    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }
}