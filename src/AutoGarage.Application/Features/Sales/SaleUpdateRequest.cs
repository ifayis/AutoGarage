using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Sales;

public sealed class SaleUpdateRequest
{
    public Guid? CustomerId { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal DiscountAmount { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal LabourCharge { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}