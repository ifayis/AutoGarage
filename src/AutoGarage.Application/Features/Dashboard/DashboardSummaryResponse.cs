using AutoGarage.Application.Features.Finance;

namespace AutoGarage.Application.Features.Dashboard;

public sealed class DashboardSummaryResponse
{
    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public DateTime GeneratedAtUtc { get; set; }

    public FinanceSummaryResponse Finance { get; set; }
        = new();

    public DashboardInventoryResponse Inventory { get; set; }
        = new();

    public int TotalSales { get; set; }

    public decimal TotalSalesAmount { get; set; }

    public int TotalPurchases { get; set; }

    public decimal TotalPurchaseAmount { get; set; }

    public int TotalExpenses { get; set; }

    public int ActiveCustomers { get; set; }

    public int ActiveSuppliers { get; set; }
}