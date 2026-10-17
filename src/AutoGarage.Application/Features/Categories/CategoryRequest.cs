
using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Categories;

public class CategoryRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string CategoryName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}
