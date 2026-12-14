namespace AutoGarage.Domain.Entities;

public sealed class Vehicle
{
    public Guid VehicleId { get; set; } = Guid.NewGuid();

    public string RegistrationNumber { get; set; }
        = string.Empty;

    public string Manufacturer { get; set; }
        = string.Empty;

    public string VehicleName { get; set; }
        = string.Empty;

    public int Model { get; set; }

    public long Odometer { get; set; }

    public DateTime LastVisitedAt { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public long? CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public long? DeletedBy { get; set; }

    public ICollection<VehicleVisit> Visits { get; set; }
        = new List<VehicleVisit>();
}