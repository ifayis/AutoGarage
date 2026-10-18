
namespace AutoGarage.Domain.Entities;

public class StockMovement
{
    public Guid StockMovementId { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public Guid InventoryLotId { get; set; }
    public InventoryLot? InventoryLot { get; set; }

    public string MovementType { get; set; } = string.Empty;

    public decimal QuantityIn { get; set; }

    public decimal QuantityOut { get; set; }

    public decimal UnitCost { get; set; }

    public string? ReferenceType { get; set; }

    public long? ReferenceId { get; set; }

    public DateTime MovementDate { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
}
