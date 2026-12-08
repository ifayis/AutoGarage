namespace AutoGarage.Application.Features.Reports.Export;

public sealed class ReportExportRequest
{
    public string Format { get; set; } = "xlsx";

    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }

    public string? Search { get; set; }

    public Guid? ProductId { get; set; }

    public Guid? CategoryId { get; set; }

    public Guid? CustomerId { get; set; }

    public Guid? SupplierId { get; set; }

    public Guid? ExpenseCategoryId { get; set; }

    public Guid? InventoryLotId { get; set; }

    public Guid? ReferenceId { get; set; }

    public string? Brand { get; set; }

    public string? PaymentStatus { get; set; }

    public string? PaymentMethod { get; set; }

    public string? StockStatus { get; set; }

    public string? MovementType { get; set; }

    public string? ReferenceType { get; set; }

    public string? Direction { get; set; }

    public string? SortBy { get; set; }

    public bool LowStockOnly { get; set; }

    public bool UnassignedCustomerOnly { get; set; }

    public bool? OutstandingOnly { get; set; }

    public bool RecoverableVATOnly { get; set; }

    public bool LossMakingOnly { get; set; }
}