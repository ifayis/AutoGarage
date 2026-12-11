namespace AutoGarage.Application.Features.Invoices;

public sealed class SaleInvoicePaymentResponse
{
    public Guid SalePaymentId { get; set; }

    public string PaymentMethod { get; set; } =
        string.Empty;

    public decimal Amount { get; set; }

    public string? PaymentReference { get; set; }

    public DateTime PaidAt { get; set; }
}