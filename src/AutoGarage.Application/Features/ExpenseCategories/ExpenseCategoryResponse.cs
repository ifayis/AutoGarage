namespace AutoGarage.Application.Features.ExpenseCategories;

public sealed class ExpenseCategoryResponse
{
    public Guid ExpenseCategoryId { get; set; }

    public string CategoryName { get; set; } = string.Empty;

    public int TotalExpenses { get; set; }

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? DeletedAt { get; set; }
}