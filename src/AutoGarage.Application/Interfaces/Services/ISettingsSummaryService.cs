using AutoGarage.Application.Features.Settings.Summary;

namespace AutoGarage.Application.Interfaces.Services;

public interface ISettingsSummaryService
{
    Task<SettingsSummaryResponse> GetAsync(
        CancellationToken cancellationToken = default);
}