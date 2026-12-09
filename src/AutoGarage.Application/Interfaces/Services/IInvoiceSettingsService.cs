using AutoGarage.Application.Features.Settings.Invoice;

namespace AutoGarage.Application.Interfaces.Services;

public interface IInvoiceSettingsService
{
    Task<InvoiceSettingsResponse> GetAsync(
        CancellationToken cancellationToken = default);

    Task<InvoiceSettingsResponse> UpdateAsync(
        UpdateInvoiceSettingsRequest request,
        CancellationToken cancellationToken = default);
}