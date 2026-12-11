using AutoGarage.Application.Features.Invoices;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface ISaleInvoiceRepository
{
    Task<SaleInvoiceReadResult?> GetAsync(
        Guid saleId,
        int? revisionNumber = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SaleInvoiceRevisionResponse>?>
        GetRevisionsAsync(
            Guid saleId,
            CancellationToken cancellationToken = default);

    Task<bool> ReconstructLegacyAsync(
        Guid saleId,
        CancellationToken cancellationToken = default);
}

public sealed class SaleInvoiceReadResult
{
    public SaleInvoiceSnapshot Snapshot { get; init; } =
        null!;

    public bool IsLatestRevision { get; init; }

    public bool IsCancelled { get; init; }

    public string Status { get; init; } =
        string.Empty;

    public decimal CurrentGrandTotal { get; init; }

    public Guid? CurrentCustomerId { get; init; }

    public int PrintCopies { get; init; } = 1;

    public bool AutoOpenPrintDialog { get; init; }

    public IReadOnlyList<SaleInvoicePaymentResponse>
        Payments
    { get; init; } =
        Array.Empty<SaleInvoicePaymentResponse>();
}