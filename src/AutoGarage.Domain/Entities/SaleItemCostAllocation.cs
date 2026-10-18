
namespace AutoGarage.Domain.Entities;

public class SaleItemCostAllocation
{
    public Guid SaleItemCostAllocationId { get; set; }

    public Guid SaleItemId { get; set; }
    public SaleItem? SaleItem { get; set; }

    public Guid InventoryLotId { get; set; }
    public InventoryLot? InventoryLot { get; set; }

    public decimal QuantityAllocated { get; set; }

    public decimal UnitCost { get; set; }

    public decimal TotalCost { get; set; }

    public DateTime CreatedAt { get; set; }
}
