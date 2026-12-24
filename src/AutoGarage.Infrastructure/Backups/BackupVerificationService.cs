using System.Security.Cryptography;
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups;

internal sealed class BackupVerificationService
    : IBackupVerificationService
{
    private readonly IBackupCatalogService _catalog;
    private readonly IBackupStorageService _storage;
    private readonly IBackupEncryptionService _encryption;
    private readonly BackupFileIntegrityService _integrity;

    public BackupVerificationService(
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

    public async Task<BackupVerificationResponse> VerifyAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        BackupValidation.RequireBackupId(id);

        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Backup verification requires Windows.");
        }

        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var history = await _catalog.GetByIdAsync(
            id,
            cancellationToken);

        if (history is null || history.IsDeleted)
        {
            return Reject(id, "BackupNotFound");
        }

        if (history.BackupHistoryId != id)
        {
            return Reject(id, "CatalogIdentityMismatch");
        }

        if (history.Status != BackupStatus.Completed.ToString() ||
            !history.IsSuccessful ||
            history.BackupCompletedAt is null ||
            history.FailureCode is not null)
        {
            return Reject(id, "CatalogNotCompleted");
        }

        if (!history.IsEncrypted ||
            !history.IncludesDatabase)
        {
            return Reject(id, "UnsupportedBackup");
        }

        var expectedFileName =
            $"{id:N}{BackupStorageOptions.PackageExtension}";

        if (!string.Equals(
                history.BackupFileName,
                expectedFileName,
                StringComparison.Ordinal))
        {
            return Reject(id, "PackageIdentityMismatch");
        }

        if (history.PackageFormatVersion !=
            BackupStorageOptions.PackageFormatVersion)
        {
            return Reject(id, "UnsupportedPackageVersion");
        }

        if (history.FileSizeBytes is null or <= 0 ||
            string.IsNullOrWhiteSpace(
                history.Sha256Checksum) ||
            history.Sha256Checksum.Length != 64 ||
            !history.Sha256Checksum.All(Uri.IsHexDigit))
        {
            return Reject(id, "InvalidIntegrityMetadata");
        }

        cancellationToken.ThrowIfCancellationRequested();

        Stream package;

        try
        {
            package = await _storage.OpenReadAsync(
                id,
                cancellationToken);
        }
        catch (FileNotFoundException)
        {
            return Reject(id, "PackageMissing");
        }

        await using (package)
        {
            if (!package.CanRead || !package.CanSeek)
            {
                throw new InvalidOperationException(
                    "Backup storage returned an unusable stream.");
            }

            if (package.Length != history.FileSizeBytes.Value)
            {
                return Reject(id, "PackageSizeMismatch");
            }

            package.Position = 0;

            var checksumValid =
                await _integrity.VerifySha256Async(
                    package,
                    history.Sha256Checksum,
                    cancellationToken);

            if (!checksumValid)
            {
                return Reject(id, "PackageChecksumMismatch");
            }

            cancellationToken.ThrowIfCancellationRequested();

            package.Position = 0;

            try
            {
                await _encryption.DecryptAsync(
                    package,
                    Stream.Null,
                    recoveryPassphrase: null,
                    cancellationToken: cancellationToken);
            }
            catch (CryptographicException)
            {
                return Reject(id, "PackageAuthenticationFailed");
            }
            catch (InvalidDataException)
            {
                return Reject(id, "InvalidPackageFormat");
            }
            catch (EndOfStreamException)
            {
                return Reject(id, "IncompletePackage");
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (package.Position != package.Length)
            {
                return Reject(id, "UnexpectedPackageContent");
            }

            var latest = await _catalog.GetByIdAsync(
                id,
                cancellationToken);

            if (latest is null ||
                latest.IsDeleted ||
                latest.BackupHistoryId != id ||
                latest.Status != history.Status ||
                latest.IsSuccessful != history.IsSuccessful ||
                latest.IsEncrypted != history.IsEncrypted ||
                latest.IncludesDatabase != history.IncludesDatabase ||
                latest.BackupFileName != history.BackupFileName ||
                latest.FileSizeBytes != history.FileSizeBytes ||
                latest.PackageFormatVersion !=
                    history.PackageFormatVersion ||
                latest.BackupCompletedAt !=
                    history.BackupCompletedAt ||
                latest.FailureCode != history.FailureCode ||
                latest.UpdatedAt != history.UpdatedAt ||
                !string.Equals(
                    latest.Sha256Checksum,
                    history.Sha256Checksum,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Reject(id, "CatalogChangedDuringVerification");
            }

            return new BackupVerificationResponse
            {
                BackupHistoryId = id,
                IsVerified = true,
                VerifiedAt = DateTime.UtcNow,
                FailureCode = null
            };
        }
    }

    private static BackupVerificationResponse Reject(
        Guid id,
        string failureCode)
    {
        return new BackupVerificationResponse
        {
            BackupHistoryId = id,
            IsVerified = false,
            VerifiedAt = null,
            FailureCode = failureCode
        };
    }
}