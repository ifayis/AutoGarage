namespace AutoGarage.Domain.Entities;

public class Expense
{
    public Guid ExpenseId { get; set; }

    public Guid ExpenseCategoryId { get; set; }

    public ExpenseCategory? ExpenseCategory { get; set; }

    public DateTime ExpenseDate { get; set; }

    public string Description { get; set; } = string.Empty;

    public string CurrencyCode { get; set; } = "OMR";

    public decimal Amount { get; set; }

    public decimal VATRate { get; set; }

    public decimal VATAmount { get; set; }

    public decimal RecoverableVATAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public string PaymentMethod { get; set; } = "Cash";

    public string? ReferenceNumber { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }
}