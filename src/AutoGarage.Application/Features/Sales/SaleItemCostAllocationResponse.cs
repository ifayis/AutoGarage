namespace AutoGarage.Application.Features.Sales;

public sealed class SaleItemCostAllocationResponse
{
    public Guid SaleItemCostAllocationId { get; set; }

    public Guid InventoryLotId { get; set; }

    public decimal QuantityAllocated { get; set; }

    public decimal UnitCost { get; set; }

    public decimal TotalCost { get; set; }
}