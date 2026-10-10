namespace AutoGarage.Domain.Entities;

public class ProductLocation
{
    public long ProductLocationId { get; set; }

    public long ProductId { get; set; }

    public long StoreRoomLocationId { get; set; }

    public bool IsPrimary { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}