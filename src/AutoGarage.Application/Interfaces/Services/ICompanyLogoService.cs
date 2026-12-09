using AutoGarage.Application.Features.Settings.Company;

namespace AutoGarage.Application.Interfaces.Services;

public interface ICompanyLogoService
{
    Task<CompanyLogoResponse> UploadAsync(
        Stream content,
        CancellationToken cancellationToken = default);

    Task<byte[]?> GetAsync(
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        CancellationToken cancellationToken = default);

    bool Exists(string? logoPath);
}