using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Purchases;

public sealed class PurchaseResponse
{
    public Guid PurchaseId { get; set; }

    public string PurchaseNumber { get; set; } = string.Empty;

    public Guid SupplierId { get; set; }

    public string SupplierName { get; set; } = string.Empty;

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

    public string? Notes { get; set; }

    public string Status { get; set; } = "Draft";

    public List<PurchaseItemResponse> Items { get; set; } = new();

    public List<PurchasePaymentResponse> Payments { get; set; } = new();
}

public sealed class PurchaseItemResponse
{
    public Guid PurchaseItemId { get; set; }

    public Guid ProductId { get; set; }

    public string ProductCode { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string Unit { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitCost { get; set; }

    public decimal VATRate { get; set; }

    public decimal VATAmount { get; set; }

    public decimal LineTotal { get; set; }
}

