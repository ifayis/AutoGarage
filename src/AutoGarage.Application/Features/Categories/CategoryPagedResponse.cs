
namespace AutoGarage.Application.Features.Categories;

public sealed class CategoryPagedResponse
{
    public IReadOnlyList<CategoryResponse> Items { get; set; } =
        Array.Empty<CategoryResponse>();

    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages =>
        PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);
}
