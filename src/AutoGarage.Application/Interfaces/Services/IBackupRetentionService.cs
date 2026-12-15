using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupRetentionService
{
    Task ApplyAsync(CancellationToken cancellationToken = default);
}
