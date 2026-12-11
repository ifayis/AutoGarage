using AutoGarage.Application.Features.Invoices;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Documents.Invoices;
using QuestPDF.Fluent;

namespace AutoGarage.Infrastructure.Services;

public sealed class SaleInvoicePdfService
    : ISaleInvoicePdfService
{
    private readonly ISaleInvoiceService _invoiceService;

    public SaleInvoicePdfService(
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
                "Invoice revision must be greater than zero.");
        }

        var invoice = await _invoiceService.GetAsync(
            saleId,
            revisionNumber,
            cancellationToken);

        if (invoice == null)
            return null;

        var selectedPaperSize = ResolvePaperSize(
            paperSize,
            invoice.PaperSize);

        ValidateInvoice(invoice);

        cancellationToken.ThrowIfCancellationRequested();

        var document = new SaleInvoiceDocument(
            invoice,
            selectedPaperSize);

        var content = document.GeneratePdf();

        cancellationToken.ThrowIfCancellationRequested();

        if (content.Length == 0)
        {
            throw new InvalidOperationException(
                "Invoice PDF generation returned no content.");
        }

        var safeInvoiceNumber =
            InvoicePdfFormatting.SafeFileName(
                invoice.InvoiceNumber);

        var revisionSuffix =
            $"_R{invoice.RevisionNumber}";

        var statusSuffix = invoice.IsCancelled
            ? "_CANCELLED"
            : !invoice.IsLatestRevision
                ? "_SUPERSEDED"
                : string.Empty;

        var legacySuffix =
            invoice.IsLegacyReconstruction
                ? "_RECONSTRUCTED"
                : string.Empty;

        return new InvoicePdfResult
        {
            Content = content,

            FileName =
                $"Invoice_{safeInvoiceNumber}" +
                $"{revisionSuffix}" +
                $"{statusSuffix}" +
                $"{legacySuffix}" +
                $"_{selectedPaperSize}.pdf",

            ContentType = "application/pdf",

            PaperSize = selectedPaperSize
        };
    }

    private static string ResolvePaperSize(
        string? requestedPaperSize,
        string? configuredPaperSize)
    {
        if (requestedPaperSize != null)
        {
            var requested = InvoicePaperSizes.Normalize(
                requestedPaperSize);

            if (!InvoicePaperSizes.IsInvoiceSize(requested))
            {
                throw new ArgumentException(
                    "Invoice PDF supports A4 and A5. " +
                    "Use the receipt PDF service for " +
                    "thermal paper sizes.");
            }

            return requested;
        }

        if (string.IsNullOrWhiteSpace(configuredPaperSize))
            return InvoicePaperSizes.A4;

        var configured = InvoicePaperSizes.Normalize(
            configuredPaperSize);

        return InvoicePaperSizes.IsInvoiceSize(configured)
            ? configured
            : InvoicePaperSizes.A4;
    }

    private static void ValidateInvoice(
        SaleInvoiceResponse invoice)
    {
        if (invoice.Items.Count == 0)
        {
            throw new InvalidOperationException(
                "Cannot generate an invoice without items.");
        }

        if (invoice.CurrencyCode != "OMR")
        {
            throw new InvalidOperationException(
                "Only OMR invoices are supported.");
        }

        if (string.IsNullOrWhiteSpace(
                invoice.InvoiceNumber))
        {
            throw new InvalidOperationException(
                "Invoice number is missing.");
        }

        if (string.IsNullOrWhiteSpace(
                invoice.CompanyName))
        {
            throw new InvalidOperationException(
                "Company name is missing.");
        }

        var isTaxable =
            invoice.VATAmount > 0m ||
            invoice.Items.Any(x => x.VATRate > 0m);

        if (isTaxable &&
            string.IsNullOrWhiteSpace(invoice.CompanyVATIN))
        {
            throw new InvalidOperationException(
                "Company VATIN is required for " +
                "taxable invoice PDF generation.");
        }

        if (invoice.GrandTotal < 0m ||
            invoice.AmountPaid < 0m ||
            invoice.BalanceDue < 0m)
        {
            throw new InvalidOperationException(
                "Invoice contains invalid financial amounts.");
        }

        if (invoice.GrandTotal - invoice.AmountPaid
            != invoice.BalanceDue)
        {
            throw new InvalidOperationException(
                "Invoice payment balance does not reconcile.");
        }
    }
}