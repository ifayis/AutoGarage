namespace AutoGarage.Application.Features.Reports.ProductPerformance;

public sealed class ProductPerformanceReportItemResponse
{
    public Guid ProductId { get; set; }

    public string ProductCode { get; set; }
        = string.Empty;

    public string ProductName { get; set; }
        = string.Empty;

    public Guid CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public string? Brand { get; set; }

    public string Unit { get; set; }
        = string.Empty;

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public int TotalSales { get; set; }

    public long QuantitySold { get; set; }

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

    public decimal AverageSellingPrice =>
        QuantitySold > 0
            ? Math.Round(
                NetSalesRevenue / QuantitySold,
                3,
                MidpointRounding.AwayFromZero)
            : 0m;

    public decimal AverageCostPrice =>
        QuantitySold > 0
            ? Math.Round(
                CostOfGoodsSold / QuantitySold,
                3,
                MidpointRounding.AwayFromZero)
            : 0m;

    public decimal CurrentSellingPrice { get; set; }

    public int CurrentAvailableStock { get; set; }

    public decimal CurrentInventoryValue { get; set; }

    public int MinimumStock { get; set; }

    public int RestockLevel { get; set; }

    public string CurrentStockStatus =>
        CurrentAvailableStock <= 0
            ? "OutOfStock"
            : CurrentAvailableStock <= MinimumStock
                ? "Critical"
                : CurrentAvailableStock <= RestockLevel
                    ? "LowStock"
                    : "InStock";

    public bool IsLossMaking =>
        GrossProfit < 0m;

    public DateTime? FirstSaleDate { get; set; }

    public DateTime? LastSaleDate { get; set; }
}