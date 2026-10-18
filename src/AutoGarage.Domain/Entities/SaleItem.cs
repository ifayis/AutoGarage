
namespace AutoGarage.Domain.Entities;

public class SaleItem
{
    public Guid SaleItemId { get; set; }

    public Guid SaleId { get; set; }
    public Sale? Sale { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitSellingPrice { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal VATRate { get; set; } = 5.00m;

    public decimal VATAmount { get; set; }

    public decimal LineTotal { get; set; }

    public decimal CostOfGoodsSold { get; set; }

    public decimal GrossProfit { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<SaleItemCostAllocation> CostAllocations { get; set; }
        = new List<SaleItemCostAllocation>();
}
