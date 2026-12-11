namespace AutoGarage.Application.Interfaces.Services;

public interface ISaleInvoicePdfService
{
    Task<InvoicePdfResult?> GenerateAsync(
        Guid saleId,
        string? paperSize = null,
        int? revisionNumber = null,
        CancellationToken cancellationToken = default);
}

public sealed class InvoicePdfResult
{
    public byte[] Content { get; init; } =
        Array.Empty<byte>();

    public string FileName { get; init; } =
        string.Empty;

    public string ContentType { get; init; } =
        "application/pdf";

    public string PaperSize { get; init; } =
        "A4";
}