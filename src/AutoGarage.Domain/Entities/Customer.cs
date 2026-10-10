namespace AutoGarage.Domain.Entities;

public class Customer
{
    public long CustomerId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? MobileNumber { get; set; }

    public string? Address { get; set; }

    public string? VATIN { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }
}