using AutoGarage.Application.Features.Settings.VAT;

namespace AutoGarage.Application.Interfaces.Services;

public interface IVatSettingsService
{
    Task<VatSettingsResponse?> GetCurrentAsync(
        CancellationToken cancellationToken = default);

    Task<VatSettingsResponse?> GetEffectiveAsync(
        DateTime effectiveDate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VatSettingsResponse>> GetHistoryAsync(
        CancellationToken cancellationToken = default);

    Task<VatSettingsResponse> CreateAsync(
        CreateVatSettingsRequest request,
        CancellationToken cancellationToken = default);

    Task<decimal> GetEffectiveVatRateAsync(
        DateTime effectiveDate,
        CancellationToken cancellationToken = default);
}