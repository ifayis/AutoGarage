namespace AutoGarage.Application.Features.Reports.Common;

public class ReportPagedRequest
{
    public string? Search { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}