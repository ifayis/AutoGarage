using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.Financial;

public sealed class OutstandingReportRequest
    : ReportPagedRequest
{
    public bool OutstandingOnly { get; set; } = true;
}