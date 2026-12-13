namespace AutoGarage.Domain.Entities;

public sealed class VehicleVisit
{
    public Guid VehicleVisitId { get; set; } = Guid.NewGuid();

    public Guid VehicleId { get; set; }

    public DateTime VisitDate { get; set; }

    public long Odometer { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public long? CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }

    public Vehicle Vehicle { get; set; } = null!;
}