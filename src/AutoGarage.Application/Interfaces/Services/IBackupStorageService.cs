using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupStorageService
{
    Task<Stream> OpenReadAsync(Guid id, CancellationToken cancellationToken = default);
    Task StoreAsync(Guid id, Stream encryptedPackage, CancellationToken cancellationToken = default);
    Task CopyToExternalAsync(Guid id, string destinationDirectory, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
