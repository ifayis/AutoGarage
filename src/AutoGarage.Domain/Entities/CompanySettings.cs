namespace AutoGarage.Domain.Entities;

public class CompanySettings
{
    public Guid CompanySettingsId { get; set; }

    public string CompanyName { get; set; } = "AutoGarage";

    public string? ArabicCompanyName { get; set; }

    public string? Phone1 { get; set; }

    public string? Phone2 { get; set; }

    public string? Email { get; set; }

    public string? CRNumber { get; set; }

    public string? VATIN { get; set; }

    public string? POBox { get; set; }

    public string? PostalCode { get; set; }

    public string? AddressLine1 { get; set; }

    public string? AddressLine2 { get; set; }

    public string? City { get; set; }

    public string Country { get; set; } = "Sultanate of Oman";

    public string? BankName { get; set; }

    public string? BankAccountNumber { get; set; }

    public string? BankAccountHolderName { get; set; }

    public string? LogoPath { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}