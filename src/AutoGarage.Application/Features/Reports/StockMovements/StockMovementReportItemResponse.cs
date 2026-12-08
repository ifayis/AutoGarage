namespace AutoGarage.Application.Features.Reports.StockMovements;

public sealed class StockMovementReportItemResponse
{
    public Guid StockMovementId { get; set; }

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

    public Guid InventoryLotId { get; set; }

    public string MovementType { get; set; }
        = string.Empty;

    public int QuantityIn { get; set; }

    public int QuantityOut { get; set; }

    public long NetQuantity =>
        (long)QuantityIn - QuantityOut;

    public string Direction =>
        QuantityIn > 0 && QuantityOut > 0
            ? "Mixed"
            : QuantityIn > 0
                ? "In"
                : QuantityOut > 0
                    ? "Out"
                    : "None";

    public string CurrencyCode { get; set; } = "OMR";

    public decimal UnitCost { get; set; }

    public decimal IncomingStockValue =>
        QuantityIn * UnitCost;

    public decimal OutgoingStockValue =>
        QuantityOut * UnitCost;

    public decimal NetMovementValue =>
        IncomingStockValue -
        OutgoingStockValue;

    public string? ReferenceType { get; set; }

    public Guid? ReferenceId { get; set; }

    public DateTime MovementDate { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
}