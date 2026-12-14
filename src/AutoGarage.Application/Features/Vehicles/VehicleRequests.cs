using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Vehicles;

public sealed class CreateVehicleRequest
{
    [Required]
    [MaxLength(50)]
    public string RegistrationNumber { get; set; }
        = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Manufacturer { get; set; }
        = string.Empty;

    [Required]
    [MaxLength(150)]
    public string VehicleName { get; set; }
        = string.Empty;

    [Required]
    [Range(1900, 9999)]
    public int? Model { get; set; }

    [Required]
    [Range(typeof(long), "0", "9223372036854775807")]
    public long? Odometer { get; set; }

    public DateTimeOffset? VisitDate { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }
}

public sealed class UpdateVehicleRequest
{
    [Required]
    [MaxLength(50)]
    public string RegistrationNumber { get; set; }
        = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Manufacturer { get; set; }
        = string.Empty;

    [Required]
    [MaxLength(150)]
    public string VehicleName { get; set; }
        = string.Empty;

    [Required]
    [Range(1900, 9999)]
    public int? Model { get; set; }

    [Required]
    public bool? IsActive { get; set; }
}

public sealed class VehicleQueryRequest
{
    [MaxLength(150)]
    public string? Search { get; set; }

    [MaxLength(100)]
    public string? Manufacturer { get; set; }

    [MaxLength(150)]
    public string? VehicleName { get; set; }

    [Range(1900, 9999)]
    public int? Model { get; set; }

    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }

    public bool? IsActive { get; set; }

    public bool IncludeDeleted { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}