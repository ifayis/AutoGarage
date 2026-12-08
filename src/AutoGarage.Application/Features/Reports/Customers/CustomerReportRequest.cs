using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.Customers;

public sealed class CustomerReportRequest
    : ReportDatePagedRequest
{
    public Guid? CustomerId { get; set; }

    public bool OutstandingOnly { get; set; }

    public string? SortBy { get; set; } = "Revenue";
}