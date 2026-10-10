namespace AutoGarage.Domain.Entities;

public class StockBalance
{
    public long StockBalanceId { get; set; }

    public long ProductId { get; set; }

    public decimal QuantityOnHand { get; set; }

    public DateTime? LastMovementAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}