using AutoGarage.Application.Features.Invoices;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Documents.Invoices;
using QuestPDF.Fluent;

namespace AutoGarage.Infrastructure.Services;

public sealed class SaleReceiptPdfService
    : ISaleReceiptPdfService
{
    private readonly ISaleInvoiceService _invoiceService;

    public SaleReceiptPdfService(
        ISaleInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    public async Task<InvoicePdfResult?> GenerateAsync(
        Guid saleId,
        string? paperSize = null,
        int? revisionNumber = null,
        CancellationToken cancellationToken = default)
    {
        if (saleId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid sale ID is required.");
        }

        if (revisionNumber.HasValue &&
            revisionNumber.Value < 1)
        {
            throw new ArgumentException(
                "Invoice revision number must be greater than zero.");
        }

        if (!string.IsNullOrWhiteSpace(paperSize))
        {
            paperSize = NormalizePaperSize(paperSize);
        }

        var invoice = await _invoiceService.GetAsync(
            saleId,
            revisionNumber,
            cancellationToken);

        if (invoice == null)
            return null;

        var selectedPaperSize =
            !string.IsNullOrWhiteSpace(paperSize)
                ? paperSize
                : GetDefaultReceiptSize(invoice.PaperSize);

        cancellationToken.ThrowIfCancellationRequested();

        var document = new ThermalReceiptDocument(
            invoice,
            selectedPaperSize);

        var content = document.GeneratePdf();

        cancellationToken.ThrowIfCancellationRequested();

        var safeInvoiceNumber = string.Concat(
            invoice.InvoiceNumber.Select(character =>
                char.IsLetterOrDigit(character) ||
                character == '-' ||
                character == '_'
                    ? character
                    : '_'));

        var fileName =
            $"Receipt_{safeInvoiceNumber}" +
            $"_R{invoice.RevisionNumber}" +
            $"_{selectedPaperSize}.pdf";

        return new InvoicePdfResult
        {
            Content = content,

            ContentType = "application/pdf",

            FileName = fileName,

            PaperSize = selectedPaperSize
        };
    }

    private static string NormalizePaperSize(
        string paperSize)
    {
        return paperSize.Trim().ToLowerInvariant() switch
        {
            "80mm" => "80mm",

            "58mm" => "58mm",

            _ => throw new ArgumentException(
                "Receipt paper size must be 80mm or 58mm.")
        };
    }

    private static string GetDefaultReceiptSize(
        string? configuredPaperSize)
    {
        return configuredPaperSize?
            .Trim()
            .ToLowerInvariant() switch
        {
            "58mm" => "58mm",

            "80mm" => "80mm",

            _ => "80mm"
        };
    }
}