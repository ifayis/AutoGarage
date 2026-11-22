using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Purchases;

public sealed class PurchaseCreateRequest
{
    [Required]
    public Guid SupplierId { get; set; }

    [Required]
    public DateTime PurchaseDate { get; set; } = DateTime.UtcNow;

    [StringLength(100)]
    public string? SupplierInvoiceNo { get; set; }

    [Range(typeof(decimal), "0", "100")]
    public decimal DiscountAmount { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [MinLength(1)]
    public List<PurchaseItemCreateRequest> Items { get; set; } = new();
}

public sealed class PurchaseItemCreateRequest
{
    [Required]
    public Guid ProductId { get; set; }

    public int Quantity { get; set; }

    [Range(typeof(decimal), "0", "9999")]
    public decimal UnitCost { get; set; }

    [Range(typeof(decimal), "0", "9999")]
    public decimal VATRate { get; set; } = 5m;
}
