namespace AutoGarage.Application.Features.Reports.Purchases;

public sealed class PurchaseReportSummaryResponse
{
    public int TotalPurchases { get; set; }

    public int PaidPurchases { get; set; }

    public int PartiallyPaidPurchases { get; set; }

    public int UnpaidPurchases { get; set; }

    public long TotalItems { get; set; }

    public long TotalQuantity { get; set; }

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal NetPurchaseAmount =>
        SubTotal - DiscountAmount;

    public decimal VATAmount { get; set; }

    public decimal GrandTotal { get; set; }

    public decimal AmountPaid { get; set; }

    public decimal OutstandingBalance { get; set; }

    public decimal OverpaidAmount { get; set; }
}