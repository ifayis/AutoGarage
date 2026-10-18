
namespace AutoGarage.Domain.Entities;

public class Supplier
{
    public Guid SupplierId { get; set; }

    public string CompanyName { get; set; } = string.Empty;

    public string? ContactPerson { get; set; }

    public string? Mobile { get; set; }

    public string? Email { get; set; }

    public string? Address { get; set; }

    public string? VATIN { get; set; }

    public string? CRNumber { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public long? DeletedBy { get; set; }

    public ICollection<Purchase> Purchases { get; set; }
        = new List<Purchase>();
}
