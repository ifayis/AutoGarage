using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Sales;

public sealed class SaleCreateRequest
{
    public Guid? CustomerId { get; set; }

    public DateTime? SaleDate { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal DiscountAmount { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal LabourCharge { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [Required]
    [MinLength(1)]
    public List<SaleItemCreateRequest> Items { get; set; } = [];
}