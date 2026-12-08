namespace AutoGarage.Application.Features.Finance;

public sealed class FinanceSummaryResponse
{
    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public DateTime GeneratedAtUtc { get; set; }

    public string DateBasis { get; set; } =
        "Stored transaction dates";

    public ProfitLossResponse ProfitLoss { get; set; }
        = new();

    public CashFlowResponse CashFlow { get; set; }
        = new();

    public VatSummaryResponse VAT { get; set; }
        = new();

    public FinancialPositionResponse CurrentFinancialPosition
    { get; set; } = new();
}