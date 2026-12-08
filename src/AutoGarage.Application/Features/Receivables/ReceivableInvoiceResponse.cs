using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Receivables;

public sealed class ReceivableInvoiceResponse
{
    public Guid SaleId { get; set; }

    public Guid? CustomerId { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;

    public DateTime SaleDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal LabourCharge { get; set; }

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

    public List<ReceivablePaymentResponse> Payments { get; set; }
        = new();
}