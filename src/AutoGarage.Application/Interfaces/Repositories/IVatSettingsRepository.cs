using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IVatSettingsRepository
{
    Task<VatSettings?> GetEffectiveAsync(
        DateTime effectiveDate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VatSettings>> GetHistoryAsync(
        CancellationToken cancellationToken = default);

    Task<VatSettings> CreateAsync(
        VatSettings settings,
        CancellationToken cancellationToken = default);
}