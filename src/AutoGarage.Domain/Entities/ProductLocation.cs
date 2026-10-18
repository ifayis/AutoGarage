
namespace AutoGarage.Domain.Entities;

public class ProductLocation
{
    public Guid ProductLocationId { get; set; }

    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    public Guid StoreRoomLocationId { get; set; }

    public StoreRoomLocation? StoreRoomLocation { get; set; }

    public bool IsPrimary { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
