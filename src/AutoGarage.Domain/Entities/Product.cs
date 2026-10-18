
namespace AutoGarage.Domain.Entities;

public class Product
{
    public Guid ProductId { get; set; } = Guid.NewGuid();

    public string ProductCode { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string? PartName { get; set; }

    public Guid CategoryId { get; set; }

    public Category? Category { get; set; }

    public string? CarCompany { get; set; }

    public string Unit { get; set; } = "Piece";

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

    public ICollection<ProductBarcode> ProductBarcodes { get; set; } =
        new List<ProductBarcode>();

    public ICollection<InventoryLot> InventoryLots { get; set; }
    = new List<InventoryLot>();

    public ICollection<ProductLocation> ProductLocations { get; set; }
        = new List<ProductLocation>();

    public ICollection<SaleItem> SaleItems { get; set; }
        = new List<SaleItem>();

    public ICollection<StockBalance> StockBalances { get; set; }
        = new List<StockBalance>();

    public ICollection<StockMovement> StockMovements { get; set; }
        = new List<StockMovement>();
}
