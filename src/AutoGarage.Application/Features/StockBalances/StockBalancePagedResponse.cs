
namespace AutoGarage.Application.Features.StockBalances;

public sealed class StockBalancePagedResponse
{
    public List<StockBalanceResponse> Items { get; set; } = new();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages =>
        (int)Math.Ceiling(
            TotalCount / (double)Math.Max(PageSize, 1));
}
