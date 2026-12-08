namespace AutoGarage.Application.Features.Dashboard;

public sealed class DashboardTopProductResponse
{
    public Guid ProductId { get; set; }

    public string ProductCode { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string? Brand { get; set; }

    public string Unit { get; set; } = string.Empty;

    public long QuantitySold { get; set; }

    public int TotalSales { get; set; }

    public decimal NetSalesRevenue { get; set; }

    public decimal VATAmount { get; set; }

    public decimal TotalSalesAmount =>
        NetSalesRevenue + VATAmount;

    public decimal CostOfGoodsSold { get; set; }

    public decimal GrossProfit =>
        NetSalesRevenue - CostOfGoodsSold;

    public decimal? GrossProfitMargin =>
        NetSalesRevenue > 0m
            ? Math.Round(
                GrossProfit / NetSalesRevenue * 100m,
                2,
                MidpointRounding.AwayFromZero)
            : null;
}