
namespace AutoGarage.Application.Features.ProductLocations;

public sealed class ProductLocationResponse
{
    public Guid ProductLocationId { get; set; }

    public Guid ProductId { get; set; }

    public string ProductCode { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public Guid StoreRoomId { get; set; }

    public string RoomName { get; set; } = string.Empty;

    public Guid StoreRoomLocationId { get; set; }

    public string LocationCode { get; set; } = string.Empty;

    public string? RackNumber { get; set; }

    public string? ShelfNumber { get; set; }

    public string? BinNumber { get; set; }

    public string? LocationNotes { get; set; }

    public bool IsPrimary { get; set; }

    public DateTime CreatedAt { get; set; }
}
