
namespace AutoGarage.Domain.Entities;

public class Sale
{
    public Guid SaleId { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;

    public Guid? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public DateTime SaleDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal LabourCharge { get; set; }

    public decimal VATAmount { get; set; }

    public decimal GrandTotal { get; set; }

    public decimal CostOfGoodsSold { get; set; }

    public decimal GrossProfit { get; set; }

    public string Status { get; set; } = "Draft";

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public ICollection<SaleItem> SaleItems { get; set; }
        = new List<SaleItem>();

    public ICollection<SalePayment> Payments { get; set; }
        = new List<SalePayment>();
}
