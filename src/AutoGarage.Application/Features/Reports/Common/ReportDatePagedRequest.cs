namespace AutoGarage.Application.Features.Reports.Common;

public class ReportDatePagedRequest : ReportPagedRequest
{
    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }
}