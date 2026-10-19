
namespace AutoGarage.Domain.Entities;

public class StockBalance
{
    public Guid StockBalanceId { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public int QuantityOnHand { get; set; }

    public DateTime? LastMovementAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
