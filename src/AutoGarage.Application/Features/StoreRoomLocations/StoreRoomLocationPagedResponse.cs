
namespace AutoGarage.Application.Features.StoreRoomLocations;

public sealed class StoreRoomLocationPagedResponse
{
    public List<StoreRoomLocationResponse> Items { get; set; } = new();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages =>
        (int)Math.Ceiling(
            TotalCount / (double)Math.Max(PageSize, 1));
}
