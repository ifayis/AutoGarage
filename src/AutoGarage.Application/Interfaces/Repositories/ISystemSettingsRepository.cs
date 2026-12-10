using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface ISystemSettingsRepository
{
    Task<IReadOnlyList<SystemSetting>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SystemSetting>> UpdateAsync(
        IReadOnlyDictionary<string, string> values,
        CancellationToken cancellationToken = default);
}