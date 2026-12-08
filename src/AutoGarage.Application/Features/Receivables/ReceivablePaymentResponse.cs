namespace AutoGarage.Application.Features.Receivables;

public sealed class ReceivablePaymentResponse
{
    public Guid SalePaymentId { get; set; }

    public Guid SaleId { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = string.Empty;

    public string? PaymentReference { get; set; }

    public DateTime PaidAt { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
}