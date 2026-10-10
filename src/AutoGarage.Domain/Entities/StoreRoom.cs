namespace AutoGarage.Domain.Entities;

public class StoreRoom
{
    public long StoreRoomId { get; set; }

    public string RoomName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }
}