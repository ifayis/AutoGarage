
namespace AutoGarage.Application.Features.StoreRooms;

public sealed class StoreRoomResponse
{
    public Guid StoreRoomId { get; set; }

    public string RoomName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int TotalLocations { get; set; }

    public int ActiveLocations { get; set; }

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? DeletedAt { get; set; }
}