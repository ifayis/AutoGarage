namespace AutoGarage.Application.Features.Vehicles;

public sealed class VehicleVisitResponse
{
    public Guid VehicleVisitId { get; set; }

    public Guid VehicleId { get; set; }

    public DateTime VisitDate { get; set; }

    public long Odometer { get; set; }

    public long? PreviousOdometer { get; set; }

    public long? DistanceSincePreviousVisit { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }
}

public sealed class VehicleVisitListResponse
{
    public Guid VehicleId { get; set; }

    public string RegistrationNumber { get; set; } = string.Empty;

    public IReadOnlyList<VehicleVisitResponse> Items { get; set; }
        = Array.Empty<VehicleVisitResponse>();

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