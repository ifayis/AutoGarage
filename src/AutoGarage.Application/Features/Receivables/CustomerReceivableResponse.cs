namespace AutoGarage.Application.Features.Receivables;

public sealed class CustomerReceivableResponse
{
    public Guid CustomerId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string? MobileNumber { get; set; }

    public string? Email { get; set; }

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public int TotalInvoices { get; set; }

    public int UnpaidInvoices { get; set; }

    public int PartiallyPaidInvoices { get; set; }

    public int PaidInvoices { get; set; }

    public decimal TotalSales { get; set; }

    public decimal TotalPaid { get; set; }

    public decimal OutstandingBalance { get; set; }

    public DateTime? LastSaleDate { get; set; }

    public DateTime? LastPaymentDate { get; set; }

    public DateTime? OldestOutstandingInvoiceDate { get; set; }
}