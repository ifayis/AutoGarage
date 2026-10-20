
namespace AutoGarage.Application.Features.Sales;

public sealed class SaleResponse
{
    public Guid SaleId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;

    public Guid? CustomerId { get; set; }
    public string? CustomerName { get; set; }

    public DateTime SaleDate { get; set; }
    public string CurrencyCode { get; set; } = "OMR";

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal LabourCharge { get; set; }
    public decimal VATAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal CostOfGoodsSold { get; set; }
    public decimal GrossProfit { get; set; }

    public decimal AmountPaid { get; set; }
    public decimal BalanceDue => Math.Max(0m, GrandTotal - AmountPaid);

    public string Status { get; set; } = "Draft";
    public string? Notes { get; set; }

    public List<SaleItemResponse> Items { get; set; } = [];
}
