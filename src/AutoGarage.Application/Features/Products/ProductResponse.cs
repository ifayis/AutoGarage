
using AutoGarage.Application.Features.ProductLocations;

namespace AutoGarage.Application.Features.Products;

public sealed class ProductResponse
{
    public Guid ProductId { get; set; }

    public string ProductCode { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public Guid CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public string? Brand { get; set; }

    public string Unit { get; set; } = "Piece";

    public decimal SellingPrice { get; set; }

    public bool VATApplicable { get; set; }

    public int RestockLevel { get; set; }

    public int MinimumStock { get; set; }

    public int AvailableStock { get; set; }

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<ProductLocationResponse> Locations { get; set; } = new();

    public ProductLocationResponse? PrimaryLocation =>
        Locations.FirstOrDefault(x => x.IsPrimary);

    public List<string> Barcodes { get; set; } = [];
}
