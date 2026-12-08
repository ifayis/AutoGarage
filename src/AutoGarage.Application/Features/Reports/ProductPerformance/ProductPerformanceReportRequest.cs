using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.ProductPerformance;

public sealed class ProductPerformanceReportRequest
    : ReportDatePagedRequest
{
    public Guid? ProductId { get; set; }

    public Guid? CategoryId { get; set; }

    public string? Brand { get; set; }

    public bool LossMakingOnly { get; set; }

    public string? SortBy { get; set; } = "Revenue";
}