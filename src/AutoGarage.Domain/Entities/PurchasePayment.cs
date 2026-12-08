namespace AutoGarage.Domain.Entities;

public class PurchasePayment
{
    public Guid PurchasePaymentId { get; set; }

    public Guid PurchaseId { get; set; }

    public Purchase? Purchase { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = "Cash";

    public string? PaymentReference { get; set; }

    public DateTime PaidAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
}