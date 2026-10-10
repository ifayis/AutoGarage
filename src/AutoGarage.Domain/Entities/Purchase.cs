namespace AutoGarage.Domain.Entities;

public class Purchase
{
    public long PurchaseId { get; set; }

    public string PurchaseNumber { get; set; } = string.Empty;

    public long SupplierId { get; set; }

    public DateTime PurchaseDate { get; set; }

    public string? SupplierInvoiceNo { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal VATAmount { get; set; }

    public decimal GrandTotal { get; set; }

    public string? Notes { get; set; }

    public string Status { get; set; } = "Draft";

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }
}