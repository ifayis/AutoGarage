using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Sales;

public sealed class SalePaymentCreateRequest
{
    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string PaymentMethod { get; set; } = "Cash";

    [Range(typeof(decimal), "0.001", "999999999999999")]
    public decimal Amount { get; set; }

    [StringLength(150)]
    public string? PaymentReference { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}