using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Infrastructure.Backups.Restore;

internal enum RestoreCatalogAction
{
    None = 0,
    CompleteSelectedAndInsertRecovery = 1
}

internal sealed record RestoreCatalogReconciliationPlan(
    Guid OperationId,
    Guid SelectedBackupId,
    Guid RecoveryBackupId,
    RestoreCatalogAction Action)
{
    internal static RestoreCatalogReconciliationPlan Create(
        OfflineRestoreRecord record,
        RestoreCatalogSnapshot snapshot,
        BackupHistory? selected,
        BackupHistory? recovery,
        string verifiedServerName,
        string expectedDatabase)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(snapshot);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            verifiedServerName);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedDatabase);

        if (expectedDatabase is not (
            "AutoGarage_BackupTests" or
            "AutoGarage_RestoreTests"))
        {
            throw new InvalidOperationException(
                "Production catalog reconciliation is disabled.");
        }

        if (record.OperationId == Guid.Empty ||
            record.BackupHistoryId == Guid.Empty ||
            record.RecoveryBackupId is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            recoveryId == record.BackupHistoryId ||
            record.SelectedBackupSetGuid is not Guid backupSetGuid ||
            backupSetGuid == Guid.Empty ||
            record.TargetDatabase != expectedDatabase ||
            record.State != "Executing" ||
            record.LastCheckpoint != "StagingCleaned" ||
            record.CheckpointAtUtc is null ||
            record.PreviousRestoreHistoryId is null or < 0 ||
            record.FailureStage is not null ||
            record.FailedAtUtc.HasValue)
        {
            throw new InvalidDataException(
                "Restore operation is not eligible for " +
                "catalog reconciliation.");
        }

        snapshot.Validate(
            record.OperationId,
            verifiedServerName,
            expectedDatabase,
            record.BackupHistoryId,
            recoveryId,
            backupSetGuid);

        var selectedEntry = snapshot.Selected
            ?? throw new InvalidDataException(
                "Selected catalog snapshot is missing.");

        var recoveryEntry = snapshot.Recovery
            ?? throw new InvalidDataException(
                "Recovery catalog snapshot is missing.");

        if (record.RecoveryPackageSizeBytes is null or <= 0 ||
            record.RecoveryPackageSizeBytes !=
                recoveryEntry.FileSizeBytes ||
            string.IsNullOrWhiteSpace(
                record.RecoveryPackageSha256) ||
            !string.Equals(
                record.RecoveryPackageSha256,
                recoveryEntry.Sha256Checksum,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Recovery snapshot evidence does not match " +
                "the restore journal.");
        }

        if (snapshot.CapturedAtUtc < record.CreatedAtUtc ||
            snapshot.CapturedAtUtc >
                record.CheckpointAtUtc.Value)
        {
            throw new InvalidDataException(
                "Catalog snapshot timestamp is outside " +
                "the restore operation.");
        }

        if (selected is null)
        {
            throw new InvalidDataException(
                "Selected backup history is missing. " +
                "Automatic reconstruction is prohibited.");
        }

        if (selected.IsDeleted ||
            selected.DeletedAt.HasValue ||
            selected.DeletedBy.HasValue)
        {
            throw new InvalidDataException(
                "Deleted selected backup cannot be reconciled.");
        }

        if (selected.BackupHistoryId !=
                selectedEntry.BackupHistoryId ||
            !string.Equals(
                selected.BackupFileName,
                selectedEntry.BackupFileName,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Selected backup catalog identity mismatch.");
        }

        if (recovery is not null)
        {
            EnsureCompletedMatch(
                recovery,
                recoveryEntry,
                expectedDatabase,
                isRecovery: true);
        }

        if (selected.Status ==
            BackupStatus.Completed.ToString())
        {
            EnsureCompletedMatch(
                selected,
                selectedEntry,
                expectedDatabase,
                isRecovery: false);

            if (recovery is null)
            {
                throw new InvalidDataException(
                    "Unexpected partially reconciled catalog.");
            }

            return new RestoreCatalogReconciliationPlan(
                record.OperationId,
                record.BackupHistoryId,
                recoveryId,
                RestoreCatalogAction.None);
        }

        EnsureInitialSnapshotMatch(
            selected,
            selectedEntry);

        if (recovery is not null)
        {
            throw new InvalidDataException(
                "Recovery history already exists while " +
                "the selected history is incomplete.");
        }

        return new RestoreCatalogReconciliationPlan(
            record.OperationId,
            record.BackupHistoryId,
            recoveryId,
            RestoreCatalogAction
                .CompleteSelectedAndInsertRecovery);
    }

    private static void EnsureCompletedMatch(
        BackupHistory history,
        RestoreCatalogEntry expected,
        string expectedDatabase,
        bool isRecovery)
    {
        var actual = RestoreCatalogSnapshot.CaptureEntry(
            history,
            expectedDatabase,
            isRecovery);

        if (actual != expected)
        {
            throw new InvalidDataException(
                "Existing completed catalog metadata " +
                "conflicts with the protected snapshot.");
        }
    }

    private static void EnsureInitialSnapshotMatch(
        BackupHistory history,
        RestoreCatalogEntry expected)
    {
        if (history.BackupHistoryId !=
                expected.BackupHistoryId ||
            history.BackupFileName !=
                expected.BackupFileName ||
            history.BackupType != expected.BackupType ||
            history.BackupStartedAt !=
                expected.BackupStartedAt ||
            history.CreatedBy != expected.CreatedBy ||
            history.Status !=
                BackupStatus.InProgress.ToString() ||
            history.IsSuccessful ||
            history.IsEncrypted ||
            history.IsVerified ||
            !history.IncludesDatabase ||
            history.IncludesApplicationFiles ||
            history.IsDeleted ||
            history.DeletedAt.HasValue ||
            history.DeletedBy.HasValue ||
            history.FailureCode is not null ||
            !string.IsNullOrEmpty(history.ErrorMessage) ||
            !string.IsNullOrEmpty(history.VerificationError) ||
            history.FileSizeBytes.HasValue ||
            history.Sha256Checksum is not null ||
            history.PackageFormatVersion.HasValue ||
            history.BackupCompletedAt.HasValue ||
            history.VerifiedAt.HasValue ||
            history.VerifiedBy.HasValue ||
            history.UpdatedAt.HasValue ||
            history.UpdatedBy.HasValue)
        {
            throw new InvalidDataException(
                "Selected backup does not match the " +
                "expected initial database snapshot.");
        }

        if (history.IsProtected && !expected.IsProtected)
        {
            throw new InvalidDataException(
                "Catalog reconciliation cannot remove " +
                "backup protection.");
        }

        if (history.IsMonthlyRecoveryPoint &&
            !expected.IsMonthlyRecoveryPoint)
        {
            throw new InvalidDataException(
                "Catalog reconciliation cannot remove " +
                "monthly recovery protection.");
        }

        if (history.RetainUntilUtc.HasValue &&
            (!expected.RetainUntilUtc.HasValue ||
             history.RetainUntilUtc.Value >
                expected.RetainUntilUtc.Value))
        {
            throw new InvalidDataException(
                "Catalog reconciliation cannot shorten " +
                "existing retention.");
        }

        if (history.DatabaseName is not null &&
            !string.Equals(
                history.DatabaseName,
                expected.DatabaseName,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Selected catalog database metadata conflicts.");
        }

        if (history.IsExternalCopyCreated ||
            history.ExternalBackupPath is not null ||
            history.ExternalCopyCreatedAt.HasValue ||
            history.ExternalCopyError is not null)
        {
            throw new InvalidDataException(
                "Unexpected external backup metadata " +
                "requires review.");
        }

        if (history.ApplicationVersion is not null &&
            history.ApplicationVersion !=
                expected.ApplicationVersion)
        {
            throw new InvalidDataException(
                "Application version metadata conflicts.");
        }

        if (history.SqlServerVersion is not null &&
            history.SqlServerVersion !=
                expected.SqlServerVersion)
        {
            throw new InvalidDataException(
                "SQL Server version metadata conflicts.");
        }

        if (history.LatestMigration is not null &&
            history.LatestMigration !=
                expected.LatestMigration)
        {
            throw new InvalidDataException(
                "Migration metadata conflicts.");
        }

        if (history.EncryptionKeyId is not null &&
            history.EncryptionKeyId != expected.EncryptionKeyId)
        {
            throw new InvalidDataException(
                "Encryption key identity conflicts.");
        }
    }
}