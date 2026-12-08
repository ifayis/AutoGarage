using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Payables;

public sealed class PayablePurchaseResponse
{
    public Guid PurchaseId { get; set; }

    public Guid SupplierId { get; set; }

    public string PurchaseNumber { get; set; } = string.Empty;

    public DateTime PurchaseDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal VATAmount { get; set; }

    public decimal GrandTotal { get; set; }

    public decimal AmountPaid =>
        Payments.Sum(x => x.Amount);

    public decimal BalanceDue =>
        GrandTotal - AmountPaid;

    public string PaymentStatus =>
        BalanceDue <= 0m
            ? PaymentStatuses.Paid
            : AmountPaid > 0m
                ? PaymentStatuses.PartiallyPaid
                : PaymentStatuses.Unpaid;

    public string Status { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public List<PayablePaymentResponse> Payments { get; set; }
        = new();
}