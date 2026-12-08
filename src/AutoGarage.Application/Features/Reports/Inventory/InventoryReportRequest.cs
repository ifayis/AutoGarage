using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.Inventory;

public sealed class InventoryReportRequest
    : ReportPagedRequest
{
    public Guid? CategoryId { get; set; }

    public Guid? ProductId { get; set; }

    public string? Brand { get; set; }

    public string? StockStatus { get; set; }

    public bool LowStockOnly { get; set; }

    public string? SortBy { get; set; } = "StockStatus";
}