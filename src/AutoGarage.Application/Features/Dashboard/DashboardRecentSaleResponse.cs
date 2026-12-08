using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Dashboard;

public sealed class DashboardRecentSaleResponse
{
    public Guid SaleId { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;

    public Guid? CustomerId { get; set; }

    public string? CustomerName { get; set; }

    public DateTime SaleDate { get; set; }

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