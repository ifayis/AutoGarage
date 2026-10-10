namespace AutoGarage.Domain.Entities;

public class SaleItemCostAllocation
{
    public long SaleItemCostAllocationId { get; set; }

    public long SaleItemId { get; set; }

    public long InventoryLotId { get; set; }

    public decimal QuantityAllocated { get; set; }

    public decimal UnitCost { get; set; }

    public decimal TotalCost { get; set; }

    public DateTime CreatedAt { get; set; }
}