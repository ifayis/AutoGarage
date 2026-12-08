namespace AutoGarage.Application.Features.Purchases;

public sealed class PurchasePaymentResponse
{
    public Guid PurchasePaymentId { get; set; }

    public Guid PurchaseId { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = string.Empty;

    public string? PaymentReference { get; set; }

    public DateTime PaidAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
}