
namespace AutoGarage.Domain.Entities;

public class StoreRoom
{
    public Guid StoreRoomId { get; set; }

    public string RoomName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public ICollection<StoreRoomLocation> Locations { get; set; }
        = new List<StoreRoomLocation>();
}
