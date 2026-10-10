namespace AutoGarage.Domain.Entities;

public class SaleItem
{
    public long SaleItemId { get; set; }

    public long SaleId { get; set; }

    public long ProductId { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitSellingPrice { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal VATRate { get; set; } = 5.00m;

    public decimal VATAmount { get; set; }

    public decimal LineTotal { get; set; }

    public decimal CostOfGoodsSold { get; set; }

    public decimal GrossProfit { get; set; }

    public DateTime CreatedAt { get; set; }
}