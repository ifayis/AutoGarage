namespace AutoGarage.Application.Features.Settings.Invoice;

public sealed class InvoiceSettingsResponse
{
    public Guid InvoiceSettingsId { get; set; }

    public string InvoiceTitle { get; set; } = "Tax Invoice";

    public string InvoicePrefix { get; set; } = "INV-";

    public string PaperSize { get; set; } = "A4";

    public bool ShowCompanyLogo { get; set; } = true;

    public bool ShowVAT { get; set; } = true;

    public bool ShowCustomerDetails { get; set; } = true;

    public bool ShowPaymentDetails { get; set; } = true;

    public bool ShowStoreLocation { get; set; }

    public bool ShowCRNumber { get; set; } = true;

    public bool ShowVATIN { get; set; } = true;

    public bool ShowProductCode { get; set; } = true;

    public bool ShowBarcode { get; set; }

    public bool ShowCashierName { get; set; }

    public int PrintCopies { get; set; } = 1;

    public bool AutoOpenPrintDialog { get; set; }

    public string? TermsAndConditions { get; set; }

    public string? FooterText { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public int CurrencyDecimalPlaces { get; set; } = 3;

    public bool ShowBankDetails { get; set; } = true;

    public bool ShowAmountInWords { get; set; } = true;

    public bool ShowCustomerBalance { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}