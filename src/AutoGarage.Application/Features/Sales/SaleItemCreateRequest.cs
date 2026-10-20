
namespace AutoGarage.Application.Features.Sales;

public sealed class SaleItemCreateRequest
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitSellingPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal VATRate { get; set; } = 5m;
}
