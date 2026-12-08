namespace AutoGarage.Application.Features.Reports.Expenses;

public sealed class ExpenseReportSummaryResponse
{
    public int TotalExpenses { get; set; }

    public int TotalCategories { get; set; }

    public decimal TotalExpenseAmount { get; set; }

    public decimal TotalVATAmount { get; set; }

    public decimal TotalRecoverableVATAmount { get; set; }

    public decimal TotalNonRecoverableVATAmount =>
        TotalVATAmount - TotalRecoverableVATAmount;

    public decimal TotalRecognizedExpenseAmount =>
        TotalExpenseAmount +
        TotalNonRecoverableVATAmount;

    public decimal TotalPaidAmount { get; set; }

    public decimal AverageExpenseAmount =>
        TotalExpenses > 0
            ? Math.Round(
                TotalRecognizedExpenseAmount /
                TotalExpenses,
                3,
                MidpointRounding.AwayFromZero)
            : 0m;

    public List<ExpenseCategoryBreakdownResponse>
        CategoryBreakdown
    { get; set; } = new();

    public List<ExpensePaymentBreakdownResponse>
        PaymentBreakdown
    { get; set; } = new();
}

public sealed class ExpenseCategoryBreakdownResponse
{
    public Guid ExpenseCategoryId { get; set; }

    public string CategoryName { get; set; }
        = string.Empty;

    public int TotalExpenses { get; set; }

    public decimal Amount { get; set; }

    public decimal VATAmount { get; set; }

    public decimal RecoverableVATAmount { get; set; }

    public decimal TotalPaidAmount { get; set; }

    public decimal RecognizedExpenseAmount =>
        Amount + VATAmount - RecoverableVATAmount;
}

public sealed class ExpensePaymentBreakdownResponse
{
    public string PaymentMethod { get; set; }
        = string.Empty;

    public int TotalExpenses { get; set; }

    public decimal TotalPaidAmount { get; set; }
}