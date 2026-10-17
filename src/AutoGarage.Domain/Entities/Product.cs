
namespace AutoGarage.Domain.Entities;

public class Product
{
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string? PartName { get; set; }
    public long CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string? Brand { get; set; }
    public string? Description { get; set; }
    public string Unit { get; set; } = "Piece";
    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public bool VATApplicable { get; set; }
    public decimal RestockLevel { get; set; }
    public decimal MinimumStock { get; set; }
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public long? DeletedBy { get; set; }

    public List<string> Barcodes { get; set; } = [];
}
