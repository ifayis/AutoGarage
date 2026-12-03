using AutoGarage.Application.Features.ProductLocations;

namespace AutoGarage.Application.Features.StockBalances;

public sealed class StockBalanceResponse
{
    public Guid ProductId { get; set; }

    public string ProductCode { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public Guid CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public string? Brand { get; set; }

    public string Unit { get; set; } = string.Empty;

    public int AvailableStock { get; set; }

    public int MinimumStock { get; set; }

    public int RestockLevel { get; set; }

    public decimal SellingPrice { get; set; }

    public decimal InventoryValue { get; set; }

    public string StockStatus { get; set; } = string.Empty;

    public DateTime? LastMovementAt { get; set; }

    public List<ProductLocationResponse> Locations { get; set; } = [];

    public ProductLocationResponse? PrimaryLocation =>
        Locations.FirstOrDefault(x => x.IsPrimary);
}