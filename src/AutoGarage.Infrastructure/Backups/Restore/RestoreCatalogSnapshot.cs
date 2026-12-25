using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.Restore;

internal sealed record RestoreCatalogEntry
{
    public Guid BackupHistoryId { get; init; }

    public string BackupFileName { get; init; } = "";

    public string BackupType { get; init; } = "";

    public DateTime BackupStartedAt { get; init; }

    public DateTime BackupCompletedAt { get; init; }

    public long FileSizeBytes { get; init; }

    public string Sha256Checksum { get; init; } = "";

    public int PackageFormatVersion { get; init; }

    public string? ApplicationVersion { get; init; }

    public string? DatabaseName { get; init; }

    public string? SqlServerVersion { get; init; }

    public string? LatestMigration { get; init; }

    public string? EncryptionKeyId { get; init; }

    public DateTime VerifiedAt { get; init; }

    public long? VerifiedBy { get; init; }

    public bool IsProtected { get; init; }

    public bool IsMonthlyRecoveryPoint { get; init; }

    public DateTime? RetainUntilUtc { get; init; }

    public long? CreatedBy { get; init; }

    public DateTime? UpdatedAt { get; init; }

    public long? UpdatedBy { get; init; }
}

internal sealed record RestoreCatalogSnapshot
{
    public const int CurrentVersion = 1;

    public int Version { get; init; }

    public Guid OperationId { get; init; }

    public string SqlServerName { get; init; } = "";

    public string TargetDatabase { get; init; } = "";

    public Guid SelectedBackupSetGuid { get; init; }

    public DateTime CapturedAtUtc { get; init; }

    public RestoreCatalogEntry? Selected { get; init; }

    public RestoreCatalogEntry? Recovery { get; init; }

    internal static RestoreCatalogSnapshot Create(
        OfflineRestoreRecord record,
        BackupHistory selected,
        BackupHistory recovery,
        string verifiedServerName,
        string expectedDatabase,
        Guid selectedBackupSetGuid,
        string verifiedSelectedChecksum)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(recovery);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            verifiedServerName);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedDatabase);

        if (record.State != "Preparing" ||
            record.OperationId == Guid.Empty ||
            record.BackupHistoryId == Guid.Empty ||
            record.RecoveryBackupId is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            recoveryId == record.BackupHistoryId ||
            record.FailureStage is not null ||
            record.FailedAtUtc.HasValue ||
            selectedBackupSetGuid == Guid.Empty ||
            record.TargetDatabase != expectedDatabase)
        {
            throw new InvalidDataException(
                "Invalid restore operation for catalog capture.");
        }

        if (selected.BackupHistoryId != record.BackupHistoryId ||
            recovery.BackupHistoryId != recoveryId)
        {
            throw new InvalidDataException(
                "Restore catalog identities do not match.");
        }

        if (!IsValidChecksum(verifiedSelectedChecksum) ||
            !string.Equals(
                selected.Sha256Checksum,
                verifiedSelectedChecksum,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Selected backup checksum does not match " +
                "the verified package.");
        }

        if (!IsValidChecksum(record.RecoveryPackageSha256) ||
            record.RecoveryPackageSizeBytes is null or <= 0 ||
            recovery.FileSizeBytes !=
                record.RecoveryPackageSizeBytes ||
            !string.Equals(
                recovery.Sha256Checksum,
                record.RecoveryPackageSha256,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Recovery catalog evidence mismatch.");
        }

        var snapshot = new RestoreCatalogSnapshot
        {
            Version = CurrentVersion,
            OperationId = record.OperationId,
            SqlServerName = verifiedServerName,
            TargetDatabase = expectedDatabase,
            SelectedBackupSetGuid = selectedBackupSetGuid,
            CapturedAtUtc = DateTime.UtcNow,

            Selected = CaptureEntry(
                selected,
                expectedDatabase,
                isRecovery: false),

            Recovery = CaptureEntry(
                recovery,
                expectedDatabase,
                isRecovery: true)
        };

        snapshot.Validate(
            record.OperationId,
            verifiedServerName,
            expectedDatabase,
            record.BackupHistoryId,
            recoveryId,
            selectedBackupSetGuid);

        return snapshot;
    }

    internal void Validate(
        Guid expectedOperationId,
        string expectedServerName,
        string expectedDatabase,
        Guid expectedSelectedId,
        Guid expectedRecoveryId,
        Guid expectedBackupSetGuid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedServerName);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedDatabase);

        if (Version != CurrentVersion ||
            OperationId == Guid.Empty ||
            OperationId != expectedOperationId ||
            SelectedBackupSetGuid == Guid.Empty ||
            SelectedBackupSetGuid != expectedBackupSetGuid ||
            CapturedAtUtc == default ||
            CapturedAtUtc.Kind != DateTimeKind.Utc ||
            !string.Equals(
                SqlServerName,
                expectedServerName,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                TargetDatabase,
                expectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Invalid restore catalog snapshot identity.");
        }

        if (Selected is null ||
            Recovery is null ||
            expectedSelectedId == Guid.Empty ||
            expectedRecoveryId == Guid.Empty ||
            expectedSelectedId == expectedRecoveryId ||
            Selected.BackupHistoryId != expectedSelectedId ||
            Recovery.BackupHistoryId != expectedRecoveryId)
        {
            throw new InvalidDataException(
                "Invalid snapshot backup identities.");
        }

        ValidateEntry(
            Selected,
            expectedDatabase,
            isRecovery: false);

        ValidateEntry(
            Recovery,
            expectedDatabase,
            isRecovery: true);
    }

    internal static RestoreCatalogEntry CaptureEntry(
        BackupHistory history,
        string expectedDatabase,
        bool isRecovery)
    {
        if (history.BackupHistoryId == Guid.Empty ||
            history.IsDeleted ||
            history.DeletedAt.HasValue ||
            history.DeletedBy.HasValue ||
            history.Status != BackupStatus.Completed.ToString() ||
            !history.IsSuccessful ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IsProtected ||
            !history.IncludesDatabase ||
            history.IncludesApplicationFiles ||
            history.FailureCode is not null ||
            !string.IsNullOrEmpty(history.ErrorMessage) ||
            !string.IsNullOrEmpty(history.VerificationError) ||
            history.BackupCompletedAt is null ||
            history.VerifiedAt is null ||
            history.FileSizeBytes is null or <= 0 ||
            history.PackageFormatVersion !=
                BackupStorageOptions.PackageFormatVersion ||
            !IsValidChecksum(history.Sha256Checksum))
        {
            throw new InvalidDataException(
                "Backup is not eligible for catalog capture.");
        }

        var entry = new RestoreCatalogEntry
        {
            BackupHistoryId = history.BackupHistoryId,
            BackupFileName = history.BackupFileName,
            BackupType = history.BackupType,
            BackupStartedAt = history.BackupStartedAt,
            BackupCompletedAt = history.BackupCompletedAt.Value,
            FileSizeBytes = history.FileSizeBytes.Value,
            Sha256Checksum = history.Sha256Checksum!,
            PackageFormatVersion =
                history.PackageFormatVersion.Value,

            ApplicationVersion = history.ApplicationVersion,
            DatabaseName = history.DatabaseName,
            SqlServerVersion = history.SqlServerVersion,
            LatestMigration = history.LatestMigration,
            EncryptionKeyId = history.EncryptionKeyId,

            VerifiedAt = history.VerifiedAt.Value,
            VerifiedBy = history.VerifiedBy,

            IsProtected = history.IsProtected,
            IsMonthlyRecoveryPoint =
                history.IsMonthlyRecoveryPoint,

            RetainUntilUtc = history.RetainUntilUtc,

            CreatedBy = history.CreatedBy,
            UpdatedAt = history.UpdatedAt,
            UpdatedBy = history.UpdatedBy
        };

        ValidateEntry(
            entry,
            expectedDatabase,
            isRecovery);

        return entry;
    }

    private static void ValidateEntry(
        RestoreCatalogEntry entry,
        string expectedDatabase,
        bool isRecovery)
    {
        var expectedFileName =
            $"{entry.BackupHistoryId:N}" +
            BackupStorageOptions.PackageExtension;

        if (entry.BackupHistoryId == Guid.Empty ||
            !string.Equals(
                entry.BackupFileName,
                expectedFileName,
                StringComparison.Ordinal) ||
            entry.FileSizeBytes <= 0 ||
            entry.PackageFormatVersion !=
                BackupStorageOptions.PackageFormatVersion ||
            !IsValidChecksum(entry.Sha256Checksum) ||
            !entry.IsProtected ||
            entry.BackupStartedAt == default ||
            entry.BackupCompletedAt == default ||
            entry.VerifiedAt == default ||
            entry.BackupCompletedAt < entry.BackupStartedAt ||
            entry.VerifiedAt < entry.BackupStartedAt)
        {
            throw new InvalidDataException(
                "Invalid restore catalog entry.");
        }

        if (entry.DatabaseName is not null &&
            !string.Equals(
                entry.DatabaseName,
                expectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Snapshot database identity mismatch.");
        }

        if (isRecovery)
        {
            if (entry.BackupType != BackupType.PreRestore.ToString())
            {
                throw new InvalidDataException(
                    "Recovery snapshot must contain a " +
                    "pre-restore backup.");
            }

            return;
        }

        if (entry.BackupType != BackupType.Manual.ToString() &&
            entry.BackupType != BackupType.Automatic.ToString() &&
            entry.BackupType != BackupType.PreRestore.ToString())
        {
            throw new InvalidDataException(
                "Unsupported selected backup type.");
        }
    }

    private static bool IsValidChecksum(string? checksum)
    {
        return checksum is { Length: 64 } &&
               checksum.All(Uri.IsHexDigit);
    }
}