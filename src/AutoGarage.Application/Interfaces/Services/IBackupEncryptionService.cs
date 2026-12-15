using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupEncryptionService
{
    Task EncryptAsync(Stream plaintext, Stream encryptedPackage, CancellationToken cancellationToken = default);
    Task DecryptAsync(Stream encryptedPackage, Stream plaintext, string? recoveryPassphrase, CancellationToken cancellationToken = default);
}
