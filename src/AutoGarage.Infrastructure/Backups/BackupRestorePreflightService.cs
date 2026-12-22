
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;

namespace AutoGarage.Infrastructure.Backups;

public sealed class BackupRestorePreflightService
{
    private readonly IBackupCatalogService _catalog;
    private readonly IBackupStorageService _storage;
    private readonly IBackupEncryptionService _encryption;
    private readonly BackupFileIntegrityService _integrity;

    public BackupRestorePreflightService(
        IBackupCatalogService catalog,
        IBackupStorageService storage,
        IBackupEncryptionService encryption,
        BackupFileIntegrityService integrity)
    {
        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));

        _storage = storage
            ?? throw new ArgumentNullException(nameof(storage));

        _encryption = encryption
            ?? throw new ArgumentNullException(nameof(encryption));

        _integrity = integrity
            ?? throw new ArgumentNullException(nameof(integrity));
    }

    public async Task ValidateAsync(
        Guid backupId,
        RestoreBackupRequest request,
        CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
            throw new ArgumentException(
                "Backup ID is required.", nameof(backupId));

        ArgumentNullException.ThrowIfNull(request);

        if (!request.ConfirmRestore)
            throw new InvalidOperationException(
                "Explicit restore confirmation is required.");

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "Restore operations require Windows.");

        cancellationToken.ThrowIfCancellationRequested();

        var history = await _catalog.GetByIdAsync(
            backupId, cancellationToken);

        if (history is null ||
            history.IsDeleted ||
            history.Status != BackupStatus.Completed.ToString() ||
            !history.IsSuccessful ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            !history.IsProtected ||
            history.FailureCode is not null)
        {
            throw new InvalidOperationException(
                "The selected backup is not eligible for restoration.");
        }

        var expectedFileName =
            $"{backupId:N}{BackupStorageOptions.PackageExtension}";

        if (!string.Equals(
            history.BackupFileName,
            expectedFileName,
            StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Backup filename does not match its catalog ID.");
        }

        if (string.IsNullOrWhiteSpace(history.Sha256Checksum) ||
            history.FileSizeBytes <= 0)
        {
            throw new InvalidDataException(
                "Backup integrity metadata is missing.");
        }

        await using (var package =
            await _storage.OpenReadAsync(
                backupId, cancellationToken))
        {
            if (!package.CanSeek ||
                package.Length != history.FileSizeBytes)
            {
                throw new InvalidDataException(
                    "Backup package size does not match the catalog.");
            }

            var checksum = await _integrity.ComputeSha256Async(
                package, cancellationToken);

            if (!string.Equals(
                checksum,
                history.Sha256Checksum,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "Backup package checksum verification failed.");
            }
        }

        await using (var package =
            await _storage.OpenReadAsync(
                backupId, cancellationToken))
        {
            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                request.RecoveryPassphrase,
                cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }
}
