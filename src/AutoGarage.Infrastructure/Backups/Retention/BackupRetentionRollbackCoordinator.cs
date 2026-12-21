
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups.Retention;

internal sealed class BackupRetentionRollbackCoordinator
{
    private readonly BackupRetentionJournal _journal;
    private readonly BackupRetentionRecoveryInspector _recovery;
    private readonly BackupRetentionCatalogReader _catalog;
    private readonly BackupRetentionQuarantinePaths _paths;
    private readonly BackupRetentionHandleBoundMove _mover;
    private readonly BackupFileIntegrityService _integrity;
    private readonly IBackupEncryptionService _encryption;

    private readonly SqlBackupWindowsFileIdentityReader
        _identityReader = new();

    internal BackupRetentionRollbackCoordinator(
        BackupRetentionJournal journal,
        BackupRetentionRecoveryInspector recovery,
        BackupRetentionCatalogReader catalog,
        BackupRetentionQuarantinePaths paths,
        BackupRetentionHandleBoundMove mover,
        BackupFileIntegrityService integrity,
        IBackupEncryptionService encryption)
    {
        _journal = journal
            ?? throw new ArgumentNullException(nameof(journal));
        _recovery = recovery
            ?? throw new ArgumentNullException(nameof(recovery));
        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));
        _paths = paths
            ?? throw new ArgumentNullException(nameof(paths));
        _mover = mover
            ?? throw new ArgumentNullException(nameof(mover));
        _integrity = integrity
            ?? throw new ArgumentNullException(nameof(integrity));
        _encryption = encryption
            ?? throw new ArgumentNullException(nameof(encryption));
    }

    internal async Task RollbackAsync(
        Guid operationId,
        CancellationToken cancellationToken = default)
    {
        if (operationId == Guid.Empty)
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));

        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var records = _journal.Inspect();

        var matching = records.Where(x =>
            x.OperationId == operationId).ToArray();

        if (matching.Length != 1 ||
            matching[0].State != "Deleting")
        {
            throw new InvalidOperationException(
                "Rollback requires one Deleting operation.");
        }

        if (records.Any(x =>
            x.OperationId != operationId &&
            x.State is "Prepared" or "Deleting"))
        {
            throw new InvalidOperationException(
                "Another unresolved retention operation exists.");
        }

        var record = matching[0];
        var backupId = record.BackupHistoryId;

        var assessments =
            await _recovery.InspectUnderLockAsync(
                cancellationToken);

        var assessment = assessments.SingleOrDefault(x =>
            x.OperationId == operationId);

        if (assessment is null ||
            BackupRetentionRecoveryInspector.ClassifyRecoveryState(
                assessment) != "DeletingQuarantinePresent")
        {
            throw new InvalidOperationException(
                "Retention rollback state is not safe.");
        }

        var history = await _catalog.GetIncludingDeletedAsync(
            backupId,
            cancellationToken);

        if (history is null ||
            history.IsDeleted ||
            history.Status != BackupStatus.Completed.ToString() ||
            !history.IsSuccessful ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            !string.IsNullOrEmpty(history.FailureCode) ||
            history.FileSizeBytes is null ||
            history.FileSizeBytes <= 0 ||
            string.IsNullOrWhiteSpace(history.Sha256Checksum) ||
            !string.Equals(
                history.BackupFileName,
                $"{backupId:N}.agbackup",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Backup catalog is inconsistent with rollback.");
        }

        var quarantinePath = _paths.GetQuarantinePath(backupId);
        var primaryPath = _paths.GetPackagePath(backupId);

        if (Path.Exists(primaryPath))
        {
            throw new IOException(
                "Primary backup destination is occupied.");
        }

        var quarantineDirectory =
            Path.GetDirectoryName(quarantinePath)
            ?? throw new InvalidOperationException(
                "Invalid quarantine directory.");

        var entries = Directory.GetFileSystemEntries(
            quarantineDirectory,
            "*",
            SearchOption.TopDirectoryOnly);

        if (entries.Length != 1 ||
            !string.Equals(
                Path.GetFullPath(entries[0]),
                Path.GetFullPath(quarantinePath),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Unexpected retention quarantine contents.");
        }

        SqlBackupWindowsFileIdentity expectedIdentity;

        await using (var package = new FileStream(
            quarantinePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            1024 * 1024,
            FileOptions.Asynchronous |
            FileOptions.SequentialScan))
        {
            expectedIdentity =
                _identityReader.Read(package.SafeFileHandle);

            if (package.Length != history.FileSizeBytes.Value ||
                expectedIdentity.SizeBytes != package.Length)
            {
                throw new InvalidDataException(
                    "Quarantined package size mismatch.");
            }

            var checksum =
                await _integrity.ComputeSha256Async(
                    package,
                    cancellationToken);

            if (!string.Equals(
                checksum,
                history.Sha256Checksum,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "Quarantined package checksum mismatch.");
            }

            package.Position = 0;

            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                recoveryPassphrase: null,
                cancellationToken: cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();

        _journal.MarkRollingBack(operationId);

        _mover.MoveBackVerified(
            backupId,
            expectedIdentity);

        if (Path.Exists(quarantinePath))
        {
            throw new IOException(
                "Quarantine package remains after rollback.");
        }

        using (var restored = new FileStream(
            primaryPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read))
        {
            var actualIdentity =
                _identityReader.Read(restored.SafeFileHandle);

            if (actualIdentity != expectedIdentity)
            {
                throw new InvalidDataException(
                    "Restored backup identity mismatch.");
            }
        }

        _journal.MarkRolledBack(operationId);
    }

    internal async Task CompleteInterruptedRollbackAsync(
        Guid operationId,
        CancellationToken cancellationToken = default)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Operation ID cannot be empty.",
                nameof(operationId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var records = _journal.Inspect();

        var matching = records.Where(x =>
            x.OperationId == operationId).ToArray();

        if (matching.Length != 1 ||
            matching[0].State != "RollingBack")
        {
            throw new InvalidOperationException(
                "Interrupted rollback requires one Deleting journal.");
        }

        var assessments =
            await _recovery.InspectUnderLockAsync(
                cancellationToken);

        var assessment = assessments.SingleOrDefault(x =>
            x.OperationId == operationId);

        if (assessment is null ||
            BackupRetentionRecoveryInspector.ClassifyRecoveryState(
                assessment) != "RollingBackSourcePresent")
        {
            throw new InvalidOperationException(
                "Primary package recovery state is inconsistent.");
        }

        var backupId = matching[0].BackupHistoryId;

        var history = await _catalog.GetIncludingDeletedAsync(
            backupId,
            cancellationToken);

        if (history is null ||
            history.IsDeleted ||
            history.Status != BackupStatus.Completed.ToString() ||
            !history.IsSuccessful ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            !string.IsNullOrEmpty(history.FailureCode) ||
            history.FileSizeBytes is null ||
            history.FileSizeBytes <= 0 ||
            string.IsNullOrWhiteSpace(history.Sha256Checksum) ||
            !string.Equals(
                history.BackupFileName,
                $"{backupId:N}.agbackup",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Catalog does not describe a valid active backup.");
        }

        var primaryPath = _paths.GetPackagePath(backupId);

        await using (var package = new FileStream(
            primaryPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            1024 * 1024,
            FileOptions.Asynchronous |
            FileOptions.SequentialScan))
        {
            var identity =
                _identityReader.Read(package.SafeFileHandle);

            if (package.Length != history.FileSizeBytes.Value ||
                identity.SizeBytes != package.Length)
            {
                throw new InvalidDataException(
                    "Restored package size mismatch.");
            }

            var checksum = await _integrity.ComputeSha256Async(
                package,
                cancellationToken);

            if (!string.Equals(
                checksum,
                history.Sha256Checksum,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "Restored package checksum mismatch.");
            }

            package.Position = 0;

            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                recoveryPassphrase: null,
                cancellationToken: cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();

        _journal.MarkRolledBack(operationId);
    }
}
