using AutoGarage.Application.Features.Settings.Company;

namespace AutoGarage.Application.Interfaces.Services;

public interface ICompanySettingsService
{
    Task<CompanySettingsResponse> GetAsync(
        CancellationToken cancellationToken = default);

    Task<CompanySettingsResponse> UpdateAsync(
        UpdateCompanySettingsRequest request,
        CancellationToken cancellationToken = default);
}