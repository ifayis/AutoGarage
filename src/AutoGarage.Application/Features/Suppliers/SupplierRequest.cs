using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Suppliers;

public sealed class SupplierRequest
{
    [Required, StringLength(200, MinimumLength = 2)]
    public string CompanyName { get; set; } = string.Empty;

    [StringLength(150)]
    public string? ContactPerson { get; set; }

    [StringLength(30)]
    public string? Mobile { get; set; }

    [EmailAddress, StringLength(254)]
    public string? Email { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [StringLength(50)]
    public string? VATIN { get; set; }

    [StringLength(50)]
    public string? CRNumber { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;
}
