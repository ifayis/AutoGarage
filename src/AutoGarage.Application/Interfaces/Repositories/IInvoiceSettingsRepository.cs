using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IInvoiceSettingsRepository
{
    Task<InvoiceSettings?> GetAsync(
        CancellationToken cancellationToken = default);

    Task<InvoiceSettings> UpdateAsync(
        Action<InvoiceSettings> updateAction,
        CancellationToken cancellationToken = default);
}