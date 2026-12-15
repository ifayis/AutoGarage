using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface IMaintenanceModeService
{
    bool IsEnabled { get; }
    Task<IAsyncDisposable> EnterAsync(CancellationToken cancellationToken = default);
}
