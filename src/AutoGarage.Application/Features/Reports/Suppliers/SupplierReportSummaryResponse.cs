namespace AutoGarage.Application.Features.Reports.Suppliers;

public sealed class SupplierReportSummaryResponse
{
    public int TotalSuppliers { get; set; }

    public int SuppliersWithOutstanding { get; set; }

    public int TotalPurchases { get; set; }

    public int PaidPurchases { get; set; }

    public int PartiallyPaidPurchases { get; set; }

    public int UnpaidPurchases { get; set; }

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

    public decimal AveragePurchaseValue =>
        TotalPurchases > 0
            ? Math.Round(
                GrandTotal / TotalPurchases,
                3,
                MidpointRounding.AwayFromZero)
            : 0m;
}