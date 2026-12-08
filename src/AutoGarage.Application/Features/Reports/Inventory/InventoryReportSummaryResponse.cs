namespace AutoGarage.Application.Features.Reports.Inventory;

public sealed class InventoryReportSummaryResponse
{
    public int TotalProducts { get; set; }

    public int InStockProducts { get; set; }

    public int LowStockProducts { get; set; }

    public int CriticalStockProducts { get; set; }

    public int OutOfStockProducts { get; set; }

    public int TotalStockAlerts =>
        LowStockProducts +
        CriticalStockProducts +
        OutOfStockProducts;

    public long TotalAvailableQuantity { get; set; }

    public long TotalFIFOAvailableQuantity { get; set; }

    public long TotalAvailableLots { get; set; }

    public long TotalSuggestedRestockQuantity
    { get; set; }

    public int ProductsWithStockMismatch { get; set; }

    public decimal TotalInventoryValue { get; set; }

    public decimal TotalEstimatedSellingValue
    { get; set; }

    public decimal TotalEstimatedGrossProfit =>
        TotalEstimatedSellingValue -
        TotalInventoryValue;
}