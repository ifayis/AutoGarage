
using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.StoreRoomLocations;

public sealed class StoreRoomLocationRequest
{
    [Required]
    public Guid StoreRoomId { get; set; }

    [Required]
    [StringLength(100)]
    public string LocationCode { get; set; } = string.Empty;

    [StringLength(50)]
    public string? RackNumber { get; set; }

    [StringLength(50)]
    public string? ShelfNumber { get; set; }

    [StringLength(50)]
    public string? BinNumber { get; set; }

    [StringLength(1000)]
    public string? LocationNotes { get; set; }

    public bool IsActive { get; set; } = true;
}
