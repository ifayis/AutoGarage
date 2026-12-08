namespace AutoGarage.Application.Features.Finance;

public sealed class FinancialPositionResponse
{
    public DateTime GeneratedAtUtc { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public decimal CustomerReceivables { get; set; }

    public decimal UnassignedReceivables { get; set; }

    public decimal TotalReceivables =>
        CustomerReceivables + UnassignedReceivables;

    public decimal TotalPayables { get; set; }

    public decimal InventoryValue { get; set; }

    public long InventoryQuantity { get; set; }

    public int ProductsInStock { get; set; }

    public int OutstandingSalesCount { get; set; }

    public int OutstandingPurchasesCount { get; set; }

    public decimal NetReceivablesPosition =>
        TotalReceivables - TotalPayables;

    public decimal InventoryAndReceivablesLessPayables =>
        InventoryValue + TotalReceivables - TotalPayables;
}