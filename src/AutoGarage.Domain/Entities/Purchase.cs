
namespace AutoGarage.Domain.Entities;

public class Purchase
{
    public Guid PurchaseId { get; set; }

    public string PurchaseNumber { get; set; } = string.Empty;

    public Guid SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    public DateTime PurchaseDate { get; set; }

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

    public ICollection<PurchaseItem> PurchaseItems { get; set; }
        = new List<PurchaseItem>();

    public ICollection<PurchasePayment> Payments { get; set; }
    = new List<PurchasePayment>();
}
