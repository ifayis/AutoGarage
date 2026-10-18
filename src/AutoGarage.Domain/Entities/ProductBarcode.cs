
namespace AutoGarage.Domain.Entities;

public class ProductBarcode
{
    public Guid ProductBarcodeId { get; set; }

    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    public string Barcode { get; set; } = string.Empty;

    public bool IsPrimary { get; set; }

    public DateTime CreatedAt { get; set; }
}
