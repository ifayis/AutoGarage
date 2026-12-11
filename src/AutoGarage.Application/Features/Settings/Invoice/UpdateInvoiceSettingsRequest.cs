using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Settings.Invoice;

public sealed class UpdateInvoiceSettingsRequest
{
    [Required]
    [MaxLength(100)]
    public string InvoiceTitle { get; set; } = "Tax Invoice";

    [Required]
    [MaxLength(10)]
    public string PaperSize { get; set; } = "A4";

    public bool ShowCompanyLogo { get; set; } = true;

    public bool ShowVAT { get; set; } = true;

    public bool ShowCustomerDetails { get; set; } = true;

    public bool ShowPaymentDetails { get; set; } = true;

    public bool ShowStoreLocation { get; set; } = false;

    public bool ShowCRNumber { get; set; } = true;

    public bool ShowVATIN { get; set; } = true;

    public bool ShowProductCode { get; set; } = true;

    public bool ShowBarcode { get; set; } = false;

    public bool ShowCashierName { get; set; } = false;

    public bool ShowBankDetails { get; set; } = true;

    public bool ShowAmountInWords { get; set; } = true;

    public bool ShowCustomerBalance { get; set; } = true;

    [Range(1, 5)]
    public int PrintCopies { get; set; } = 1;

    public bool AutoOpenPrintDialog { get; set; } = false;

    [MaxLength(2000)]
    public string? TermsAndConditions { get; set; }

    [MaxLength(500)]
    public string? FooterText { get; set; }
}