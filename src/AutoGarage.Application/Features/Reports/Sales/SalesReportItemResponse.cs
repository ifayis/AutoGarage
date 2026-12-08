using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Reports.Sales;

public sealed class SalesReportItemResponse
{
    public Guid SaleId { get; set; }

    public string InvoiceNumber { get; set; }
        = string.Empty;

    public Guid? CustomerId { get; set; }

    public string? CustomerName { get; set; }

    public DateTime SaleDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public int TotalItems { get; set; }

    public long TotalQuantity { get; set; }

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal LabourCharge { get; set; }

    public decimal NetSalesRevenue =>
        SubTotal -
        DiscountAmount +
        LabourCharge;

    public decimal VATAmount { get; set; }

    public decimal GrandTotal { get; set; }

    public decimal CostOfGoodsSold { get; set; }

    public decimal GrossProfit =>
        NetSalesRevenue - CostOfGoodsSold;

    public decimal? GrossProfitMargin =>
        NetSalesRevenue > 0m
            ? Math.Round(
                GrossProfit /
                NetSalesRevenue * 100m,
                2,
                MidpointRounding.AwayFromZero)
            : null;

    public decimal AmountPaid { get; set; }

    public decimal BalanceDue =>
        GrandTotal - AmountPaid;

    public string PaymentStatus =>
        BalanceDue <= 0m
            ? PaymentStatuses.Paid
            : AmountPaid > 0m
                ? PaymentStatuses.PartiallyPaid
                : PaymentStatuses.Unpaid;

    public string Status { get; set; }
        = string.Empty;
}