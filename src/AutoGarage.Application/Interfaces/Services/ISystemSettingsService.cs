using AutoGarage.Application.Features.Settings.System;

namespace AutoGarage.Application.Interfaces.Services;

public interface ISystemSettingsService
{
    Task<SystemSettingsResponse> GetAsync(
        CancellationToken cancellationToken = default);

    Task<SystemSettingsResponse> UpdateAsync(
        UpdateSystemSettingsRequest request,
        CancellationToken cancellationToken = default);
}