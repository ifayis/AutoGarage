
using AutoGarage.Application.Features.ProductLocations;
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

    [Required]
    public Guid CategoryId { get; set; }

    [StringLength(150)]
    public string? Brand { get; set; }

    [Required]
    [StringLength(50)]
    public string Unit { get; set; } = "Piece";

    [Range(typeof(decimal), "0", "99.99")]
    public decimal SellingPrice { get; set; }

    public bool VATApplicable { get; set; }

    public int RestockLevel { get; set; }

    public int MinimumStock { get; set; }

    public bool IsActive { get; set; } = true;

    public List<ProductLocationRequest>? Locations { get; set; }

    public List<string> Barcodes { get; set; } = [];

}
