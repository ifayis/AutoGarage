
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed record BackupScheduledPackageAssessment(
    Guid BackupHistoryId,
    bool CatalogValid,
    bool PackageVerified,
    bool RequiresManualReview,
    string Classification,
    string Message);

internal sealed class BackupScheduledPackageVerifier
{
    private readonly AutoGarageDbContext _context;
    private readonly IBackupStorageService _storage;
    private readonly BackupFileIntegrityService _integrity;
    private readonly IBackupEncryptionService _encryption;

    public BackupScheduledPackageVerifier(
        AutoGarageDbContext context,
        IBackupStorageService storage,
        BackupFileIntegrityService integrity,
        IBackupEncryptionService encryption)
    {
        _context = context
            ?? throw new ArgumentNullException(nameof(context));

        _storage = storage
            ?? throw new ArgumentNullException(nameof(storage));

        _integrity = integrity
            ?? throw new ArgumentNullException(nameof(integrity));

        _encryption = encryption
            ?? throw new ArgumentNullException(nameof(encryption));
    }

    internal async Task<BackupScheduledPackageAssessment> InspectAsync(
        Guid backupHistoryId,
        CancellationToken cancellationToken = default)
    {
        if (backupHistoryId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup history ID is required.",
                nameof(backupHistoryId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Include soft-deleted records so that a deleted
        // backup cannot be mistaken for a missing backup.
        var history = await _context.BackupHistories
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.BackupHistoryId == backupHistoryId,
                cancellationToken);

        if (history is null)
        {
            return Reject(
                backupHistoryId,
                "MissingBackupHistory",
                "Matching backup history was not found.");
        }

        var expectedFileName = $"{backupHistoryId:N}.agbackup";

        var catalogValid =
            history.BackupType == BackupType.Automatic.ToString() &&
            history.Status == BackupStatus.Completed.ToString() &&
            history.IsSuccessful &&
            history.IsEncrypted &&
            history.IsVerified &&
            history.IncludesDatabase &&
            history.IsProtected &&
            !history.IsDeleted &&
            history.FailureCode is null &&
            history.FileSizeBytes is > 0 &&
            !string.IsNullOrWhiteSpace(history.Sha256Checksum) &&
            string.Equals(
                history.BackupFileName,
                expectedFileName,
                StringComparison.OrdinalIgnoreCase);

        if (!catalogValid)
        {
            return Reject(
                backupHistoryId,
                "InvalidBackupCatalog",
                "Backup catalog metadata is incomplete or inconsistent.");
        }

        // Retain the same stream throughout size, checksum,
        // and authenticated-decryption verification.
        // Any storage or decryption exception propagates.
        await using var package = await _storage.OpenReadAsync(
            backupHistoryId,
            cancellationToken);

        if (!package.CanRead || !package.CanSeek)
        {
            throw new InvalidOperationException(
                "Backup storage returned a non-seekable package stream.");
        }

        if (package.Length != history.FileSizeBytes!.Value)
        {
            return Reject(
                backupHistoryId,
                "PackageSizeMismatch",
                "Stored package size differs from the catalog.");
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
            return Reject(
                backupHistoryId,
                "PackageChecksumMismatch",
                "Stored package SHA-256 differs from the catalog.");
        }

        package.Position = 0;

        // Read and authenticate the complete encrypted package.
        // Stream.Null discards plaintext after verification.
        // This does not write any plaintext backup file.
        await _encryption.DecryptAsync(
            package,
            Stream.Null,
            recoveryPassphrase: null,
            cancellationToken: cancellationToken);

        return new BackupScheduledPackageAssessment(
            backupHistoryId,
            CatalogValid: true,
            PackageVerified: true,
            RequiresManualReview: true,
            Classification: "PackageVerified",
            Message:
                "Encrypted package passed catalog, size, " +
                "SHA-256 and authenticated-decryption checks. " +
                "Recovery journal and scheduling state " +
                "still require independent verification.");
    }

    private static BackupScheduledPackageAssessment Reject(
        Guid backupHistoryId,
        string classification,
        string message)
    {
        return new BackupScheduledPackageAssessment(
            backupHistoryId,
            CatalogValid: false,
            PackageVerified: false,
            RequiresManualReview: true,
            Classification: classification,
            Message: message);
    }
}