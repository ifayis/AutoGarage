
namespace AutoGarage.Domain.Entities;

public class PurchaseItem
{
    public Guid PurchaseItemId { get; set; }

    public Guid PurchaseId { get; set; }
    public Purchase? Purchase { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitCost { get; set; }

    public decimal VATRate { get; set; } = 5.00m;

    public decimal VATAmount { get; set; }

    public decimal LineTotal { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<InventoryLot> InventoryLots { get; set; }
        = new List<InventoryLot>();
}
