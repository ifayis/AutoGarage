namespace AutoGarage.Application.Features.Finance;

public sealed class ProfitLossResponse
{
    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public int TotalSales { get; set; }

    public decimal SalesSubTotal { get; set; }

    public decimal SalesDiscountAmount { get; set; }

    public decimal LabourCharges { get; set; }

    public decimal SalesVATAmount { get; set; }

    public decimal TotalSalesIncludingVAT { get; set; }

    public decimal NetSalesRevenue =>
        SalesSubTotal - SalesDiscountAmount + LabourCharges;

    public decimal CostOfGoodsSold { get; set; }

    public decimal GrossProfit =>
        NetSalesRevenue - CostOfGoodsSold;

    public decimal ExpenseAmount { get; set; }

    public decimal ExpenseVATAmount { get; set; }

    public decimal RecoverableExpenseVAT { get; set; }

    public decimal NonRecoverableExpenseVAT =>
        ExpenseVATAmount - RecoverableExpenseVAT;

    public decimal OperatingExpenses =>
        ExpenseAmount + NonRecoverableExpenseVAT;

    public decimal NetOperatingProfit =>
        GrossProfit - OperatingExpenses;

    public decimal? GrossProfitMargin =>
        NetSalesRevenue > 0m
            ? Math.Round(
                GrossProfit / NetSalesRevenue * 100m,
                2,
                MidpointRounding.AwayFromZero)
            : null;

    public decimal? OperatingProfitMargin =>
        NetSalesRevenue > 0m
            ? Math.Round(
                NetOperatingProfit / NetSalesRevenue * 100m,
                2,
                MidpointRounding.AwayFromZero)
            : null;
}