using AutoGarage.Application.Features.Invoices;

namespace AutoGarage.Application.Interfaces.Services;

public interface ISaleReceiptPdfService
{
    Task<InvoicePdfResult?> GenerateAsync(
        Guid saleId,
        string? paperSize = null,
        int? revisionNumber = null,
        CancellationToken cancellationToken = default);
}