namespace AutoGarage.Application.Features.Reports.Inventory;

public sealed class InventoryReportItemResponse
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

    public string CurrencyCode { get; set; } = "OMR";

    public decimal SellingPrice { get; set; }

    public int AvailableStock { get; set; }

    public long FIFOAvailableQuantity { get; set; }

    public int MinimumStock { get; set; }

    public int RestockLevel { get; set; }

    public string StockStatus =>
        AvailableStock <= 0
            ? "OutOfStock"
            : AvailableStock <= MinimumStock
                ? "Critical"
                : AvailableStock <= RestockLevel
                    ? "LowStock"
                    : "InStock";

    public int SuggestedRestockQuantity =>
        (int)Math.Clamp(
            (long)RestockLevel - AvailableStock,
            0L,
            int.MaxValue);

    public int AvailableLots { get; set; }

    public decimal InventoryValue { get; set; }

    public decimal EstimatedSellingValue =>
        AvailableStock * SellingPrice;

    public decimal EstimatedGrossProfit =>
        EstimatedSellingValue - InventoryValue;

    public bool HasStockMismatch =>
        AvailableStock != FIFOAvailableQuantity;

    public DateTime? LastMovementAt { get; set; }
}