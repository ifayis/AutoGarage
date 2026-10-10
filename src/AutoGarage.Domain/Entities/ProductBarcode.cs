namespace AutoGarage.Domain.Entities;

public class ProductBarcode
{
    public long ProductBarcodeId { get; set; }

    public long ProductId { get; set; }

    public string Barcode { get; set; } = string.Empty;

    public bool IsPrimary { get; set; }

    public DateTime CreatedAt { get; set; }
}