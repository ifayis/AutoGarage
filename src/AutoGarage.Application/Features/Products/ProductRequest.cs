
using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Products;

public class ProductRequest
{
    [Required, StringLength(100)]
    public string ProductCode { get; set; } = string.Empty;

    [Required, StringLength(250)]
    public string ProductName { get; set; } = string.Empty;

    [StringLength(250)]
    public string? PartName { get; set; }

    [Range(1, long.MaxValue)]
    public long CategoryId { get; set; }

    [StringLength(150)]
    public string? Brand { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    [Required, StringLength(50)]
    public string Unit { get; set; } = "Piece";

    [Range(typeof(decimal), "0", "999999999999999.999")]
    public decimal PurchasePrice { get; set; }

    [Range(typeof(decimal), "0", "999999999999999.999")]
    public decimal SellingPrice { get; set; }

    public bool VATApplicable { get; set; }

    [Range(typeof(decimal), "0", "999999999999999.999")]
    public decimal RestockLevel { get; set; }

    [Range(typeof(decimal), "0", "999999999999999.999")]
    public decimal MinimumStock { get; set; }

    public bool IsActive { get; set; } = true;

    public List<string> Barcodes { get; set; } = [];
}
