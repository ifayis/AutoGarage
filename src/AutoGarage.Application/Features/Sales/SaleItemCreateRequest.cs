using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Sales;

public sealed class SaleItemCreateRequest
{
    [Required]
    public Guid ProductId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}