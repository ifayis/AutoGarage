namespace AutoGarage.Domain.Entities;

public class ExpenseCategory
{
    public Guid ExpenseCategoryId { get; set; }

    public string CategoryName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public ICollection<Expense> Expenses { get; set; }
        = new List<Expense>();
}