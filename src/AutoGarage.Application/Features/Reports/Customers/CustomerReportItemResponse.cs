namespace AutoGarage.Application.Features.Reports.Customers;

public sealed class CustomerReportItemResponse
{
    public Guid CustomerId { get; set; }

    public string CustomerName { get; set; }
        = string.Empty;

    public string? MobileNumber { get; set; }

    public string? Email { get; set; }

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public int TotalInvoices { get; set; }

    public int PaidInvoices { get; set; }

    public int PartiallyPaidInvoices { get; set; }

    public int UnpaidInvoices { get; set; }

    public long TotalQuantity { get; set; }

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal LabourCharge { get; set; }

    public decimal NetSalesRevenue =>
        SubTotal - DiscountAmount + LabourCharge;

    public decimal VATAmount { get; set; }

    public decimal GrandTotal { get; set; }

    public decimal CostOfGoodsSold { get; set; }

    public decimal GrossProfit =>
        NetSalesRevenue - CostOfGoodsSold;

    public decimal? GrossProfitMargin =>
        NetSalesRevenue > 0m
            ? Math.Round(
                GrossProfit / NetSalesRevenue * 100m,
                2,
                MidpointRounding.AwayFromZero)
            : null;

    public decimal AmountPaid { get; set; }

    public decimal OutstandingBalance { get; set; }

    public decimal OverpaidAmount { get; set; }

    public decimal AverageInvoiceValue =>
        TotalInvoices > 0
            ? Math.Round(
                GrandTotal / TotalInvoices,
                3,
                MidpointRounding.AwayFromZero)
            : 0m;

    public DateTime? FirstSaleDate { get; set; }

    public DateTime? LastSaleDate { get; set; }
}