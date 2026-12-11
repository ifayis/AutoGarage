using AutoGarage.Application.Features.Invoices;

namespace AutoGarage.Application.Interfaces.Services;

public interface ISaleInvoiceService
{
    Task<SaleInvoiceResponse?> GetAsync(
        Guid saleId,
        int? revisionNumber = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SaleInvoiceRevisionResponse>?>
        GetRevisionsAsync(
            Guid saleId,
            CancellationToken cancellationToken = default);

    Task<SaleInvoiceResponse?> ReconstructLegacyAsync(
        Guid saleId,
        CancellationToken cancellationToken = default);
}