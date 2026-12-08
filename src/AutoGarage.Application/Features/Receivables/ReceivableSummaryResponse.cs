namespace AutoGarage.Application.Features.Receivables;

public sealed class ReceivableSummaryResponse
{
    public string CurrencyCode { get; set; } = "OMR";

    public int TotalCustomers { get; set; }

    public int CustomersWithOutstanding { get; set; }

    public int TotalInvoices { get; set; }

    public int UnpaidInvoices { get; set; }

    public int PartiallyPaidInvoices { get; set; }

    public int PaidInvoices { get; set; }

    public decimal TotalSales { get; set; }

    public decimal TotalPaid { get; set; }

    public decimal OutstandingBalance { get; set; }

    public decimal UnassignedOutstandingBalance { get; set; }

    public decimal TotalOutstandingBalance =>
        OutstandingBalance + UnassignedOutstandingBalance;
}