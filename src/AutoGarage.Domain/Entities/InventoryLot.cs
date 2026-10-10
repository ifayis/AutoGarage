namespace AutoGarage.Domain.Entities;

public class InventoryLot
{
    public long InventoryLotId { get; set; }

    public long ProductId { get; set; }

    public long PurchaseItemId { get; set; }

    public string LotNumber { get; set; } = string.Empty;

    public DateTime ReceivedDate { get; set; }

    public decimal OriginalQuantity { get; set; }

    public decimal RemainingQuantity { get; set; }

    public decimal UnitCost { get; set; }

    public bool IsExhausted { get; set; }
}