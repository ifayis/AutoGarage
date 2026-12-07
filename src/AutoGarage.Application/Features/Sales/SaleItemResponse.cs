namespace AutoGarage.Application.Features.Sales;

public sealed class SaleItemResponse
{
    public Guid SaleItemId { get; set; }
    public Guid ProductId { get; set; }

    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;

    public int Quantity { get; set; }
    public decimal UnitSellingPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal VATRate { get; set; }
    public decimal VATAmount { get; set; }
    public decimal LineTotal { get; set; }
    public decimal CostOfGoodsSold { get; set; }
    public decimal GrossProfit { get; set; }

    public List<SaleItemCostAllocationResponse> CostAllocations
    { get; set; } = [];
}