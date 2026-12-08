namespace AutoGarage.Application.Features.Finance;

public sealed class CashFlowResponse
{
    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public List<PaymentMethodSummaryResponse> PaymentMethods
    { get; set; } = new();

    public decimal CustomerPayments =>
        PaymentMethods.Sum(x => x.CustomerPayments);

    public decimal SupplierPayments =>
        PaymentMethods.Sum(x => x.SupplierPayments);

    public decimal ExpensePayments =>
        PaymentMethods.Sum(x => x.ExpensePayments);

    public decimal TotalInflow =>
        CustomerPayments;

    public decimal TotalOutflow =>
        SupplierPayments + ExpensePayments;

    public decimal NetCashFlow =>
        TotalInflow - TotalOutflow;
}

public sealed class PaymentMethodSummaryResponse
{
    public string PaymentMethod { get; set; } = string.Empty;

    public decimal CustomerPayments { get; set; }

    public decimal SupplierPayments { get; set; }

    public decimal ExpensePayments { get; set; }

    public decimal TotalInflow =>
        CustomerPayments;

    public decimal TotalOutflow =>
        SupplierPayments + ExpensePayments;

    public decimal NetCashFlow =>
        TotalInflow - TotalOutflow;
}