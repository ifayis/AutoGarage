namespace AutoGarage.Application.Features.Vehicles;

public sealed class VehicleResponse
{
    public Guid VehicleId { get; set; }

    public string RegistrationNumber { get; set; }
        = string.Empty;

    public string Manufacturer { get; set; }
        = string.Empty;

    public string VehicleName { get; set; }
        = string.Empty;

    public int Model { get; set; }

    public long Odometer { get; set; }

    public DateTime LastVisitedAt { get; set; }

    public DateTime? PreviousVisitedAt { get; set; }

    public long? PreviousOdometer { get; set; }

    public long? DistanceSincePreviousVisit { get; set; }

    public DateTime FirstVisitedAt { get; set; }

    public int TotalVisits { get; set; }

    public string? LatestVisitNotes { get; set; }

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CreatedAt { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }

    public DateTime? DeletedAt { get; set; }

    public long? DeletedBy { get; set; }
}

public sealed class VehicleListResponse
{
    public IReadOnlyList<VehicleResponse> Items { get; set; }
        = Array.Empty<VehicleResponse>();

    public int TotalCount { get; set; }

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalPages =>
        PageSize > 0
            ? (int)Math.Ceiling((double)TotalCount / PageSize)
            : 0;

    public bool HasPreviousPage => Page > 1;

    public bool HasNextPage => Page < TotalPages;
}

public sealed class VehicleSuggestionsResponse
{
    public IReadOnlyList<string> Manufacturers { get; set; }
        = Array.Empty<string>();

    public IReadOnlyList<string> VehicleNames { get; set; }
        = Array.Empty<string>();

    public IReadOnlyList<int> Models { get; set; }
        = Array.Empty<int>();
}