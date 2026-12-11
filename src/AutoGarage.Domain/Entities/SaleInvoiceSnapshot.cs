namespace AutoGarage.Domain.Entities;

public sealed class SaleInvoiceSnapshot
{
    public Guid SaleInvoiceSnapshotId { get; set; }

    public Guid SaleId { get; set; }

    public Sale? Sale { get; set; }

    public int RevisionNumber { get; set; } = 1;

    public bool IsLegacyReconstruction { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;

    public DateTime SaleDate { get; set; }

    public DateTime CapturedAtUtc { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    // Company details

    public string CompanyName { get; set; } = string.Empty;

    public string? ArabicCompanyName { get; set; }

    public string? CompanyPhone1 { get; set; }

    public string? CompanyPhone2 { get; set; }

    public string? CompanyEmail { get; set; }

    public string? CompanyCRNumber { get; set; }

    public string? CompanyVATIN { get; set; }

    public string? CompanyPOBox { get; set; }

    public string? CompanyPostalCode { get; set; }

    public string? CompanyAddressLine1 { get; set; }

    public string? CompanyAddressLine2 { get; set; }

    public string? CompanyCity { get; set; }

    public string CompanyCountry { get; set; } =
        "Sultanate of Oman";

    public byte[]? CompanyLogo { get; set; }

    // Bank details

    public string? BankName { get; set; }

    public string? BankAccountNumber { get; set; }

    public string? BankAccountHolderName { get; set; }

    // Customer details

    public Guid? CustomerId { get; set; }

    public string CustomerName { get; set; } =
        "Walk-in Customer";

    public string? CustomerMobileNumber { get; set; }

    public string? CustomerEmail { get; set; }

    public string? CustomerAddress { get; set; }

    public string? CustomerVATIN { get; set; }

    // Financial details

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal LabourCharge { get; set; }

    public decimal VATAmount { get; set; }

    public decimal GrandTotal { get; set; }

    public decimal AmountPaid { get; set; }

    public decimal BalanceDue { get; set; }

    public decimal PreviousBalance { get; set; }

    public decimal CustomerBalance { get; set; }

    public string? PaymentMethods { get; set; }

    public string? Notes { get; set; }

    // Invoice appearance

    public string InvoiceTitle { get; set; } =
        "Tax Invoice";

    public string PaperSize { get; set; } = "A4";

    public bool ShowCompanyLogo { get; set; }

    public bool ShowVAT { get; set; }

    public bool ShowCustomerDetails { get; set; }

    public bool ShowPaymentDetails { get; set; }

    public bool ShowStoreLocation { get; set; }

    public bool ShowCRNumber { get; set; }

    public bool ShowVATIN { get; set; }

    public bool ShowProductCode { get; set; }

    public bool ShowBarcode { get; set; }

    public bool ShowCashierName { get; set; }

    public bool ShowBankDetails { get; set; }

    public bool ShowAmountInWords { get; set; }

    public bool ShowCustomerBalance { get; set; }

    public string? CashierName { get; set; }

    public string? TermsAndConditions { get; set; }

    public string? FooterText { get; set; }

    public ICollection<SaleInvoiceItemSnapshot> Items
    { get; set; } =
        new List<SaleInvoiceItemSnapshot>();
}