namespace AutoGarage.Application.Features.Payables;

public sealed class SupplierPayableResponse
{
    public Guid SupplierId { get; set; }

    public string CompanyName { get; set; } = string.Empty;

    public string? ContactPerson { get; set; }

    public string? Mobile { get; set; }

    public string? Email { get; set; }

    public bool IsActive { get; set; }

    public bool IsDeleted { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public int TotalPurchases { get; set; }

    public int UnpaidPurchases { get; set; }

    public int PartiallyPaidPurchases { get; set; }

    public int PaidPurchases { get; set; }

    public decimal TotalPurchaseAmount { get; set; }

    public decimal TotalPaid { get; set; }

    public decimal OutstandingBalance { get; set; }

    public DateTime? LastPurchaseDate { get; set; }

    public DateTime? LastPaymentDate { get; set; }

    public DateTime? OldestOutstandingPurchaseDate { get; set; }
}