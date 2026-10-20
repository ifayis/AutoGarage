
namespace AutoGarage.Application.Features.Sales;

public sealed class SaleCreateRequest
{
    public Guid? CustomerId { get; set; }
    public DateTime? SaleDate { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal LabourCharge { get; set; }
    public string? Notes { get; set; }

    public List<SaleItemCreateRequest> Items { get; set; } = [];
}
