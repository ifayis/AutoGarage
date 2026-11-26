
using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Purchases;

public sealed class PurchaseUpdateRequest
{
    [Required]
    public Guid SupplierId { get; set; }

    [Required]
    public DateTime PurchaseDate { get; set; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal DiscountAmount { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [Required]
    [MinLength(1)]
    public List<PurchaseItemUpdateRequest> Items { get; set; } = new();
}

public sealed class PurchaseItemUpdateRequest
{
    [Required]
    public Guid ProductId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal UnitCost { get; set; }

    [Range(typeof(decimal), "0", "100")]
    public decimal VATRate { get; set; } = 5m;
}
