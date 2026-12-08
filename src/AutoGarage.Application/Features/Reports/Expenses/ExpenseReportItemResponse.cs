namespace AutoGarage.Application.Features.Reports.Expenses;

public sealed class ExpenseReportItemResponse
{
    public Guid ExpenseId { get; set; }

    public Guid ExpenseCategoryId { get; set; }

    public string CategoryName { get; set; }
        = string.Empty;

    public DateTime ExpenseDate { get; set; }

    public string Description { get; set; }
        = string.Empty;

    public string CurrencyCode { get; set; } = "OMR";

    public decimal Amount { get; set; }

    public decimal VATRate { get; set; }

    public decimal VATAmount { get; set; }

    public decimal RecoverableVATAmount { get; set; }

    public decimal NonRecoverableVATAmount =>
        VATAmount - RecoverableVATAmount;

    public decimal TotalAmount { get; set; }

    public decimal RecognizedExpenseAmount =>
        Amount + NonRecoverableVATAmount;

    public string PaymentMethod { get; set; }
        = string.Empty;

    public string? ReferenceNumber { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
}