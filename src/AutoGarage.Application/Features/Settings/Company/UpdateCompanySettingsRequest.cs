using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Settings.Company;

public sealed class UpdateCompanySettingsRequest
{
    [Required]
    [MaxLength(250)]
    public string CompanyName { get; set; } = string.Empty;

    [MaxLength(250)]
    public string? ArabicCompanyName { get; set; }

    [MaxLength(30)]
    public string? Phone1 { get; set; }

    [MaxLength(30)]
    public string? Phone2 { get; set; }

    [EmailAddress]
    [MaxLength(250)]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? CRNumber { get; set; }

    [MaxLength(50)]
    public string? VATIN { get; set; }

    [MaxLength(30)]
    public string? POBox { get; set; }

    [MaxLength(20)]
    public string? PostalCode { get; set; }

    [MaxLength(250)]
    public string? AddressLine1 { get; set; }

    [MaxLength(250)]
    public string? AddressLine2 { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(150)]
    public string? BankName { get; set; }

    [MaxLength(50)]
    public string? BankAccountNumber { get; set; }

    [MaxLength(250)]
    public string? BankAccountHolderName { get; set; }
}