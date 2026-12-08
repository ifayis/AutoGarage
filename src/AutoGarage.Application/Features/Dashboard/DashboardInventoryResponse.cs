namespace AutoGarage.Application.Features.Dashboard;

public sealed class DashboardInventoryResponse
{
    public string CurrencyCode { get; set; } = "OMR";

    public int TotalActiveProducts { get; set; }

    public int InStockProducts { get; set; }

    public int LowStockProducts { get; set; }

    public int CriticalStockProducts { get; set; }

    public int OutOfStockProducts { get; set; }

    public int TotalStockAlerts =>
        LowStockProducts +
        CriticalStockProducts +
        OutOfStockProducts;

    public int ProductsWithAvailableStock =>
        InStockProducts +
        LowStockProducts +
        CriticalStockProducts;

    public long TotalAvailableQuantity { get; set; }

    public decimal InventoryValue { get; set; }
}