namespace AutoGarage.Application.Features.Reports.Export;

public sealed class ReportExportResponse
{
    public byte[] Content { get; set; }
        = Array.Empty<byte>();

    public string ContentType { get; set; }
        = string.Empty;

    public string FileName { get; set; }
        = string.Empty;
}