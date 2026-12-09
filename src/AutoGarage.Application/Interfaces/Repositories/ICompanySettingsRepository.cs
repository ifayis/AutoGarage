using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface ICompanySettingsRepository
{
    Task<CompanySettings?> GetAsync(
        CancellationToken cancellationToken = default);

    Task<CompanySettings> UpdateAsync(
        Action<CompanySettings> updateAction,
        CancellationToken cancellationToken = default);
}