namespace AutoGarage.Application.Features.Payables;

public sealed class PayablePaymentResponse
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