using AutoGarage.Application.Features.Reports.Export;

namespace AutoGarage.Application.Interfaces.Services;

public interface IReportExportService
{
    Task<ReportExportResponse> ExportAsync(
        string reportType,
        ReportExportRequest request,
        CancellationToken cancellationToken = default);
}