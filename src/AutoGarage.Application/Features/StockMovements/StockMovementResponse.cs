
namespace AutoGarage.Application.Features.StockMovements;

public sealed class StockMovementResponse
{
    public Guid StockMovementId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;

    public Guid InventoryLotId { get; set; }
    public string LotNumber { get; set; } = string.Empty;

    public string MovementType { get; set; } = string.Empty;
    public int QuantityIn { get; set; }
    public int QuantityOut { get; set; }
    public decimal UnitCost { get; set; }

    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }

    public DateTime MovementDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}
