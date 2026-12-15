using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface ISqlServerBackupService
{
    Task CreateFullBackupAsync(string serverBackupPath, CancellationToken cancellationToken = default);
    Task VerifyAsync(string serverBackupPath, CancellationToken cancellationToken = default);
    Task RestoreAsync(string serverBackupPath, CancellationToken cancellationToken = default);
}
