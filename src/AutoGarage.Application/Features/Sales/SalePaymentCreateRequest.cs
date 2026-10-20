
namespace AutoGarage.Application.Features.Sales;

public sealed class SalePaymentCreateRequest
{
    public string PaymentMethod { get; set; } = "Cash";
    public decimal Amount { get; set; }
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
}
