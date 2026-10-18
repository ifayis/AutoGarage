
namespace AutoGarage.Domain.Entities;

public class InventoryLot
{
    public Guid InventoryLotId { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public Guid PurchaseItemId { get; set; }
    public PurchaseItem? PurchaseItem { get; set; }

    public string LotNumber { get; set; } = string.Empty;

    public DateTime ReceivedDate { get; set; }

    public decimal OriginalQuantity { get; set; }

    public decimal RemainingQuantity { get; set; }

    public decimal UnitCost { get; set; }

    public bool IsExhausted { get; set; }

    public ICollection<SaleItemCostAllocation> CostAllocations { get; set; }
        = new List<SaleItemCostAllocation>();
}
