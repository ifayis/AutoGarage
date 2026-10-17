
namespace AutoGarage.Application.Features.Products;

public class ProductPagedResponse
{
    public IReadOnlyList<ProductResponse> Items { get; set; }
        = Array.Empty<ProductResponse>();

    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}
