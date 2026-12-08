using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.ExpenseCategories;

public sealed class ExpenseCategoryRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string CategoryName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}