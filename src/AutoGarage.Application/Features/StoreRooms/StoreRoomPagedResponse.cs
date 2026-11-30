
namespace AutoGarage.Application.Features.StoreRooms;

public sealed class StoreRoomPagedResponse
{
    public List<StoreRoomResponse> Items { get; set; } = new();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages =>
        (int)Math.Ceiling(
            TotalCount / (double)Math.Max(PageSize, 1));
}