
using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.ProductLocations;

public sealed class ProductLocationRequest
{
    [Required]
    public Guid StoreRoomLocationId { get; set; }

    public bool IsPrimary { get; set; }
}
