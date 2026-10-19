
using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Products;

public sealed class ProductRequest
{
    [Required]
    [StringLength(100)]
    public string ProductCode { get; set; } = string.Empty;

    [Required]
    [StringLength(250, MinimumLength = 2)]
    public string ProductName { get; set; } = string.Empty;

    [StringLength(250)]
    public string? PartName { get; set; }

    [Required]
    public Guid CategoryId { get; set; }

    [StringLength(150)]
    public string? CarCompany { get; set; }

    [Required]
    [StringLength(50)]
    public string Unit { get; set; } = "Piece";

    [Range(typeof(decimal), "0", "99.99")]
    public decimal SellingPrice { get; set; }

    public bool VATApplicable { get; set; }

    [Range(typeof(decimal), "0", "10")]
    public decimal RestockLevel { get; set; }

    [Range(typeof(decimal), "0", "20")]
    public decimal MinimumStock { get; set; }

    public bool IsActive { get; set; } = true;

    public List<string> Barcodes { get; set; } = [];
}
