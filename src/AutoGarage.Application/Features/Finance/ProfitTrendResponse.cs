namespace AutoGarage.Application.Features.Finance;

public sealed class ProfitTrendResponse
{
    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public string GroupBy { get; set; } = "Daily";

    public List<ProfitTrendItemResponse> Items { get; set; }
        = new();
}

public sealed class ProfitTrendItemResponse
{
    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    public string Label { get; set; } = string.Empty;

    public int TotalSales { get; set; }

    public decimal NetSalesRevenue { get; set; }

    public decimal CostOfGoodsSold { get; set; }

    public decimal GrossProfit =>
        NetSalesRevenue - CostOfGoodsSold;

    public decimal OperatingExpenses { get; set; }

    public decimal NetOperatingProfit =>
        GrossProfit - OperatingExpenses;

    public decimal? GrossProfitMargin =>
        NetSalesRevenue > 0m
            ? Math.Round(
                GrossProfit / NetSalesRevenue * 100m,
                2,
                MidpointRounding.AwayFromZero)
            : null;

    public decimal? OperatingProfitMargin =>
        NetSalesRevenue > 0m
            ? Math.Round(
                NetOperatingProfit / NetSalesRevenue * 100m,
                2,
                MidpointRounding.AwayFromZero)
            : null;
}