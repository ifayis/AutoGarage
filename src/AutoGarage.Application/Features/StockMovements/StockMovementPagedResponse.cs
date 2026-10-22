
namespace AutoGarage.Application.Features.StockMovements;

public sealed class StockMovementPagedResponse
{
    public List<StockMovementResponse> Items { get; set; } = [];
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }

    public int TotalPages =>
        PageSize <= 0
            ? 0
            : (int)Math.Ceiling((double)TotalCount / PageSize);
}
