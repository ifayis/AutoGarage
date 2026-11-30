
namespace AutoGarage.Domain.Entities;

public class StoreRoomLocation
{
    public Guid StoreRoomLocationId { get; set; }

    public Guid StoreRoomId { get; set; }

    public StoreRoom? StoreRoom { get; set; }

    public string LocationCode { get; set; } = string.Empty;

    public string? RackNumber { get; set; }

    public string? ShelfNumber { get; set; }

    public string? BinNumber { get; set; }

    public string? LocationNotes { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }
}
