using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Purchases;

public sealed class PurchasePaymentRequest
{
    [Range(typeof(decimal), "0.001", "999999999999999.999")]
    public decimal Amount { get; set; }

    [Required]
    [StringLength(50)]
    public string PaymentMethod { get; set; } = string.Empty;

    [StringLength(150)]
    public string? PaymentReference { get; set; }

    public DateTimeOffset? PaidAt { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}