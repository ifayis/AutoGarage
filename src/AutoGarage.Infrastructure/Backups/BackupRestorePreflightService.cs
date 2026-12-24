
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using System.Security.Cryptography;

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
        await ValidateAndGetPlaintextHashAsync(
            backupId,
            request,
            cancellationToken);
    }

    internal async Task<byte[]> ValidateAndGetPlaintextHashAsync(
        Guid backupId,
        RestoreBackupRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await ValidateForAuthorizationAsync(
            backupId,
            request,
            cancellationToken);

        return result.PlaintextHash;
    }

    public async Task<(byte[] PlaintextHash, string PackageSha256)>
        ValidateForAuthorizationAsync(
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
            history.Sha256Checksum.Length != 64 ||
            !history.Sha256Checksum.All(Uri.IsHexDigit) ||
            history.FileSizeBytes is null or <= 0)
        {
            throw new InvalidDataException(
                "Backup integrity metadata is missing.");
        }

        await using var package =
            await _storage.OpenReadAsync(
                backupId,
                cancellationToken);

        if (!package.CanRead ||
            !package.CanSeek ||
            package.Length != history.FileSizeBytes.Value)
        {
            throw new InvalidDataException(
                "Backup package size does not match the catalog.");
        }

        package.Position = 0;

        var checksum = await _integrity.ComputeSha256Async(
            package,
            cancellationToken);

        if (!string.Equals(
                checksum,
                history.Sha256Checksum,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Backup package checksum verification failed.");
        }

        package.Position = 0;

        using var plaintextHasher = SHA256.Create();

        await using var hashingStream = new CryptoStream(
            Stream.Null,
            plaintextHasher,
            CryptoStreamMode.Write,
            leaveOpen: true);

        await _encryption.DecryptAsync(
            package,
            hashingStream,
            request.RecoveryPassphrase,
            cancellationToken);

        await hashingStream.FlushFinalBlockAsync(
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        var plaintextHash = plaintextHasher.Hash
            ?? throw new InvalidDataException(
                "Authenticated plaintext checksum could not be generated.");

        return (
            PlaintextHash: plaintextHash,
            PackageSha256: checksum.ToUpperInvariant());
    }
}
