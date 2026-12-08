namespace AutoGarage.Application.Features.Reports.ProductPerformance;

public sealed class ProductPerformanceReportSummaryResponse
{
    public int TotalProducts { get; set; }

    public int ProfitableProducts { get; set; }

    public int LossMakingProducts { get; set; }

    public int BreakEvenProducts { get; set; }

    public long TotalProductInvoiceOccurrences { get; set; }

    public long TotalQuantitySold { get; set; }

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal NetSalesRevenue =>
        SubTotal - DiscountAmount;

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

    public long TotalCurrentAvailableStock { get; set; }

    public decimal TotalCurrentInventoryValue { get; set; }
}