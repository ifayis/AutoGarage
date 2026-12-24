using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.Restore;

internal enum RestoreCatalogFinding
{
    CompletedMetadataPresent,
    SelectedSnapshotIncomplete,
    RecoveryHistoryMissing,
    SelectedHistoryMissing,
    DeletedHistory,
    IdentityMismatch,
    InvalidMetadata,
    RecoveryProtectionMissing,
    RecoveryEvidenceMismatch,
    ConflictingHistory
}

internal sealed record RestoreCatalogAssessmentResult(
    Guid OperationId,
    Guid SelectedBackupId,
    Guid RecoveryBackupId,
    RestoreCatalogFinding SelectedFinding,
    RestoreCatalogFinding RecoveryFinding)
{
    public bool RequiresReview =>
        SelectedFinding !=
            RestoreCatalogFinding.CompletedMetadataPresent ||
        RecoveryFinding !=
            RestoreCatalogFinding.CompletedMetadataPresent;
}

internal static class PostRestoreCatalogAssessment
{
    internal static RestoreCatalogAssessmentResult Assess(
        OfflineRestoreRecord record,
        BackupHistory? selected,
        BackupHistory? recovery,
        string expectedDatabase)
    {
        ArgumentNullException.ThrowIfNull(record);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedDatabase);

        if (record.OperationId == Guid.Empty ||
            record.BackupHistoryId == Guid.Empty ||
            record.RecoveryBackupId is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            recoveryId == record.BackupHistoryId ||
            record.State != "Completed" ||
            record.FailureStage is not null ||
            record.FailedAtUtc.HasValue ||
            !string.Equals(
                record.TargetDatabase,
                expectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Invalid completed restore identity.");
        }

        if (!IsValidChecksum(
                record.RecoveryPackageSha256) ||
            record.RecoveryPackageSizeBytes is null or <= 0)
        {
            throw new InvalidDataException(
                "Invalid archived recovery package evidence.");
        }

        var selectedFinding = AssessHistory(
            selected,
            record.BackupHistoryId,
            expectedDatabase,
            isRecovery: false);

        var recoveryFinding = AssessHistory(
            recovery,
            recoveryId,
            expectedDatabase,
            isRecovery: true);

        if (recoveryFinding ==
                RestoreCatalogFinding.CompletedMetadataPresent &&
            recovery is not null)
        {
            if (recovery.FileSizeBytes !=
                    record.RecoveryPackageSizeBytes ||
                !string.Equals(
                    recovery.Sha256Checksum,
                    record.RecoveryPackageSha256,
                    StringComparison.OrdinalIgnoreCase))
            {
                recoveryFinding =
                    RestoreCatalogFinding.RecoveryEvidenceMismatch;
            }
        }

        return new RestoreCatalogAssessmentResult(
            record.OperationId,
            record.BackupHistoryId,
            recoveryId,
            selectedFinding,
            recoveryFinding);
    }

    private static RestoreCatalogFinding AssessHistory(
        BackupHistory? history,
        Guid expectedId,
        string expectedDatabase,
        bool isRecovery)
    {
        if (history is null)
        {
            return isRecovery
                ? RestoreCatalogFinding.RecoveryHistoryMissing
                : RestoreCatalogFinding.SelectedHistoryMissing;
        }

        var expectedFileName =
            $"{expectedId:N}{BackupStorageOptions.PackageExtension}";

        if (history.BackupHistoryId != expectedId ||
            !string.Equals(
                history.BackupFileName,
                expectedFileName,
                StringComparison.Ordinal))
        {
            return RestoreCatalogFinding.IdentityMismatch;
        }

        if (history.IsDeleted)
        {
            return RestoreCatalogFinding.DeletedHistory;
        }

        if (!string.IsNullOrWhiteSpace(history.DatabaseName) &&
            !string.Equals(
                history.DatabaseName,
                expectedDatabase,
                StringComparison.Ordinal))
        {
            return RestoreCatalogFinding.IdentityMismatch;
        }

        if (isRecovery && !history.IsProtected)
        {
            return RestoreCatalogFinding.RecoveryProtectionMissing;
        }

        if (!history.IncludesDatabase ||
            history.IncludesApplicationFiles ||
            history.BackupStartedAt == default)
        {
            return RestoreCatalogFinding.InvalidMetadata;
        }

        if (!isRecovery &&
            IsInitialSnapshot(history))
        {
            return RestoreCatalogFinding.SelectedSnapshotIncomplete;
        }

        if (history.Status != BackupStatus.Completed.ToString() ||
            !history.IsSuccessful ||
            history.FailureCode is not null ||
            !string.IsNullOrEmpty(history.ErrorMessage))
        {
            return RestoreCatalogFinding.ConflictingHistory;
        }

        if (!history.IsEncrypted ||
            !history.IsVerified ||
            history.VerifiedAt is null ||
            history.BackupCompletedAt is null ||
            history.FileSizeBytes is null or <= 0 ||
            history.PackageFormatVersion !=
                BackupStorageOptions.PackageFormatVersion ||
            !IsValidChecksum(history.Sha256Checksum))
        {
            return RestoreCatalogFinding.InvalidMetadata;
        }

        if (history.BackupCompletedAt.Value <
                history.BackupStartedAt ||
            history.VerifiedAt.Value <
                history.BackupStartedAt)
        {
            return RestoreCatalogFinding.InvalidMetadata;
        }

        if (isRecovery &&
            history.BackupType != BackupType.PreRestore.ToString())
        {
            return RestoreCatalogFinding.ConflictingHistory;
        }

        if (!isRecovery &&
            history.BackupType != BackupType.Manual.ToString() &&
            history.BackupType != BackupType.Automatic.ToString() &&
            history.BackupType != BackupType.PreRestore.ToString())
        {
            return RestoreCatalogFinding.ConflictingHistory;
        }

        return RestoreCatalogFinding.CompletedMetadataPresent;
    }

    private static bool IsInitialSnapshot(
        BackupHistory history)
    {
        return
            (history.BackupType == BackupType.Manual.ToString() ||
             history.BackupType == BackupType.Automatic.ToString() ||
             history.BackupType == BackupType.PreRestore.ToString()) &&
            history.Status ==
                BackupStatus.InProgress.ToString() &&
            history.FailureCode is null &&
            string.IsNullOrEmpty(history.ErrorMessage) &&
            !history.IsSuccessful &&
            !history.IsEncrypted &&
            !history.IsVerified &&
            history.FileSizeBytes is null &&
            history.Sha256Checksum is null &&
            history.PackageFormatVersion is null &&
            history.BackupCompletedAt is null &&
            history.VerifiedAt is null &&
            history.UpdatedAt is null;
    }

    private static bool IsValidChecksum(string? checksum)
    {
        return checksum is { Length: 64 } &&
               checksum.All(Uri.IsHexDigit);
    }
}