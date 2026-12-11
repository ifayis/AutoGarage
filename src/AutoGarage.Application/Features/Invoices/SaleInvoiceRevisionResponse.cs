namespace AutoGarage.Application.Features.Invoices;

public sealed class SaleInvoiceRevisionResponse
{
    public Guid SaleInvoiceSnapshotId { get; set; }

    public int RevisionNumber { get; set; }

    public string InvoiceNumber { get; set; } =
        string.Empty;

    public DateTime CapturedAtUtc { get; set; }

    public bool IsLatestRevision { get; set; }

    public bool IsLegacyReconstruction { get; set; }

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal LabourCharge { get; set; }

    public decimal VATAmount { get; set; }

    public decimal GrandTotal { get; set; }

    public decimal AmountPaid { get; set; }

    public decimal BalanceDue { get; set; }
}