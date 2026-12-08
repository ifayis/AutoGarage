using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.Suppliers;

public sealed class SupplierReportRequest
    : ReportDatePagedRequest
{
    public Guid? SupplierId { get; set; }

    public bool OutstandingOnly { get; set; }

    public string? SortBy { get; set; } = "PurchaseAmount";
}