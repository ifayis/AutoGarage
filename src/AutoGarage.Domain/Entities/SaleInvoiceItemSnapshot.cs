namespace AutoGarage.Domain.Entities;

public sealed class SaleInvoiceItemSnapshot
{
    public Guid SaleInvoiceItemSnapshotId { get; set; }

    public Guid SaleInvoiceSnapshotId { get; set; }

    public SaleInvoiceSnapshot? InvoiceSnapshot { get; set; }

    public Guid SaleItemId { get; set; }

    public Guid ProductId { get; set; }

    public int LineNumber { get; set; }

    public string ProductCode { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string? Brand { get; set; }

    public string Unit { get; set; } = "Piece";

    public string? Barcode { get; set; }

    public string? StoreLocation { get; set; }

    public int Quantity { get; set; }

    public decimal UnitSellingPrice { get; set; }

    public decimal SubTotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal TaxableAmount { get; set; }

    public decimal VATRate { get; set; }

    public decimal VATAmount { get; set; }

    public decimal LineTotal { get; set; }
}