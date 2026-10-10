namespace AutoGarage.Domain.Entities;

public class SalePayment
{
    public long SalePaymentId { get; set; }

    public long SaleId { get; set; }

    public string PaymentMethod { get; set; } = "Cash";

    public decimal Amount { get; set; }

    public string? PaymentReference { get; set; }

    public DateTime PaidAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
}