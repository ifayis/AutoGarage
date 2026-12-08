namespace AutoGarage.Application.Features.Reports.Common;

public class ReportDateRangeRequest
{
    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }
}