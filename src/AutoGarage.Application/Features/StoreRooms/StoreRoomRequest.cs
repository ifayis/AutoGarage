
using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.StoreRooms;

public sealed class StoreRoomRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string RoomName { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}