using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Vehicles;

public sealed class CreateVehicleVisitRequest
{
    [Required]
    [Range(typeof(long), "0", "9223372036854775807")]
    public long? Odometer { get; set; }

    public DateTimeOffset? VisitDate { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }
}

public sealed class UpdateVehicleVisitRequest
{
    [Required]
    [Range(typeof(long), "0", "9223372036854775807")]
    public long? Odometer { get; set; }

    [Required]
    public DateTimeOffset? VisitDate { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }
}

public sealed class VehicleVisitQueryRequest
{
    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}