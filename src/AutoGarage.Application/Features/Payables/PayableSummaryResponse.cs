namespace AutoGarage.Application.Features.Payables;

public sealed class PayableSummaryResponse
{
    public string CurrencyCode { get; set; } = "OMR";

    public int TotalSuppliers { get; set; }

    public int SuppliersWithOutstanding { get; set; }

    public int TotalPurchases { get; set; }

    public int UnpaidPurchases { get; set; }

    public int PartiallyPaidPurchases { get; set; }

    public int PaidPurchases { get; set; }

    public decimal TotalPurchaseAmount { get; set; }

    public decimal TotalPaid { get; set; }

    public decimal OutstandingBalance { get; set; }
}