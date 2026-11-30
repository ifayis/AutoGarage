
namespace AutoGarage.Application.Features.StoreRoomLocations;

public sealed class StoreRoomLocationResponse
{
    public Guid StoreRoomLocationId { get; set; }

    public Guid StoreRoomId { get; set; }

    public string? RoomName { get; set; }

    public string LocationCode { get; set; } = string.Empty;

    public string? RackNumber { get; set; }

    public string? ShelfNumber { get; set; }

    public string? BinNumber { get; set; }

    public string? LocationNotes { get; set; }

    public int AssignedProductCount { get; set; }

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? DeletedAt { get; set; }
}
