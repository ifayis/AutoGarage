using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Dashboard;

public sealed class DashboardRecentPurchaseResponse
{
    public Guid PurchaseId { get; set; }

    public string PurchaseNumber { get; set; } = string.Empty;

    public Guid SupplierId { get; set; }

    public string SupplierName { get; set; } = string.Empty;

    public DateTime PurchaseDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public decimal GrandTotal { get; set; }

    public decimal AmountPaid { get; set; }

    public decimal BalanceDue =>
        GrandTotal - AmountPaid;

    public string PaymentStatus =>
        BalanceDue <= 0m
            ? PaymentStatuses.Paid
            : AmountPaid > 0m
                ? PaymentStatuses.PartiallyPaid
                : PaymentStatuses.Unpaid;

    public string Status { get; set; } = string.Empty;
}