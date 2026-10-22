
namespace AutoGarage.Application.Features.Sales;

public sealed class SaleItemCreateRequest
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
}
