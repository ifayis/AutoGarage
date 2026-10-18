namespace AutoGarage.Domain.Entities;

public class InvoiceSettings
{
    public Guid InvoiceSettingsId { get; set; }

    public string InvoiceTitle { get; set; } = "Tax Invoice";

    public string InvoicePrefix { get; set; } = "INV-";

    public bool ShowCompanyLogo { get; set; }

    public bool ShowVAT { get; set; }

    public bool ShowCustomerDetails { get; set; }

    public bool ShowPaymentDetails { get; set; }

    public bool ShowStoreLocation { get; set; }

    public string? TermsAndConditions { get; set; }

    public string? FooterText { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}