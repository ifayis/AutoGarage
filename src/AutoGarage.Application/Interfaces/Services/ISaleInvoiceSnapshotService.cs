using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Services;

public interface ISaleInvoiceSnapshotService
{
    Task CaptureAsync(
        Sale sale,
        bool isNewSale,
        CancellationToken cancellationToken = default);
}