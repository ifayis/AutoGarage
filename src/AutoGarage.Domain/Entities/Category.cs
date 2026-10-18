
namespace AutoGarage.Domain.Entities;

public class Category
{
    public Guid CategoryId { get; set; } = Guid.NewGuid();

    public string CategoryName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public long? DeletedBy { get; set; }

    public ICollection<Product> Products { get; set; } =
        new List<Product>();
}
