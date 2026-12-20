using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupPackageFinalizer
{
    private readonly SqlBackupRecoveryJournal _journal;
    private readonly ISqlBackupTerminationGuard _terminationGuard;
    private readonly IBackupCatalogService _catalog;
    private readonly IBackupStorageService _storage;
    private readonly IBackupEncryptionService _encryption;
    private readonly BackupFileIntegrityService _integrity;
    private readonly SqlBackupPathValidator _paths;
    private readonly SqlBackupSecureFileInspector _inspector;
    private readonly SqlBackupHandleBoundDeletion _deletion;
    private readonly SqlBackupRecoveryGate _recoveryGate;
    private readonly SqlStagingRecoveryInspector _stagingInspector;

    internal SqlBackupPackageFinalizer(
        SqlBackupRecoveryJournal journal,
        ISqlBackupTerminationGuard terminationGuard,
        IBackupCatalogService catalog,
        IBackupStorageService storage,
        IBackupEncryptionService encryption,
        BackupFileIntegrityService integrity,
        SqlBackupPathValidator paths,
        BackupStorageOptions options)
    {
        _journal = journal ?? throw new ArgumentNullException(nameof(journal));
        _terminationGuard = terminationGuard ?? throw new ArgumentNullException(nameof(terminationGuard));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _encryption = encryption ?? throw new ArgumentNullException(nameof(encryption));
        _integrity = integrity ?? throw new ArgumentNullException(nameof(integrity));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        ArgumentNullException.ThrowIfNull(options);
        _inspector = new SqlBackupSecureFileInspector(options.SqlStagingDirectory);
        _deletion = new SqlBackupHandleBoundDeletion(options.SqlStagingDirectory);
        _stagingInspector = new SqlStagingRecoveryInspector(options.SqlStagingDirectory);
        _recoveryGate = new SqlBackupRecoveryGate(_journal,_stagingInspector);
    }

    internal async Task FinalizeAsync(
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
            throw new ArgumentException("Backup ID cannot be empty.", nameof(backupId));

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("SQL finalization requires Windows.");

        using var mutex = await SqlBackupCrossProcessLock.AcquireAsync(cancellationToken);

        var history = await _catalog.GetByIdAsync(backupId, cancellationToken)
            ?? throw new InvalidOperationException("Backup history record is missing.");

        var expectedPackageName = $"{backupId:N}{BackupStorageOptions.PackageExtension}";
        if (history.IsDeleted ||
            history.IsSuccessful ||
            history.Status != BackupStatus.InProgress.ToString() ||
            history.FailureCode != "StagingFinalizationPending" ||
            history.BackupFileName != expectedPackageName ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            history.FileSizeBytes is null or <= 0 ||
            string.IsNullOrEmpty(history.Sha256Checksum) ||
            history.Sha256Checksum.Length != 64)
        {
            throw new InvalidOperationException(
                "Backup history is not eligible for secure finalization.");
        }

        var backupPath = _paths.CreateBackupPath(backupId);
        var fileName = Path.GetFileName(backupPath);

        var records = _journal.Inspect();
        var matches = records.Where(x =>
            string.Equals(x.BackupFileName, fileName,
                StringComparison.OrdinalIgnoreCase)).ToArray();

        if (matches.Length != 1 ||
            matches[0].State != SqlBackupJournalState.Completed ||
            records.Any(x => x.State is
                SqlBackupJournalState.Pending or
                SqlBackupJournalState.Recovering or
                SqlBackupJournalState.Finalizing))
            throw new InvalidOperationException(
                "Completed journal ownership is missing, ambiguous, or blocked.");

        var operationId = matches[0].OperationId;
        var execution = _journal.ReadExecutionIdentity(operationId)
            ?? throw new InvalidOperationException(
                "Persisted SQL execution identity is missing.");

        var status = await _terminationGuard.ConfirmTerminationAsync(
            execution.ToSqlIdentity());

        if (status.Status != SqlBackupTerminationStatus.Confirmed)
            throw new InvalidOperationException(
                $"SQL termination is not independently confirmed: {status.Status}");

        var expectedIdentity = _inspector.Inspect(backupPath);

        await using (var package = await _storage.OpenReadAsync(
            backupId, cancellationToken))
        {
            if (!package.CanSeek ||
                package.Length != history.FileSizeBytes.Value ||
                !await _integrity.VerifySha256Async(
                    package, history.Sha256Checksum, cancellationToken))
                throw new InvalidDataException(
                    "Stored encrypted package metadata or checksum mismatch.");
        }

        await using (var package = await _storage.OpenReadAsync(
            backupId, cancellationToken))
        {
            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                recoveryPassphrase: null,
                cancellationToken: cancellationToken);
        }

        _inspector.RequireSameIdentity(backupPath, expectedIdentity);
        cancellationToken.ThrowIfCancellationRequested();

        _journal.MarkFinalizing(operationId);

        _deletion.DeleteVerified(backupPath, expectedIdentity);

        try
        {
            File.GetAttributes(backupPath);
            throw new IOException(
                "Plaintext staging file still exists after handle-bound cleanup.");
        }
        catch (FileNotFoundException)
        {
        }

        _journal.MarkFinalized(operationId);

        history.IsSuccessful = true;
        history.Status = BackupStatus.Completed.ToString();
        history.FailureCode = null;
        history.BackupCompletedAt = DateTime.UtcNow;
        history.UpdatedAt = DateTime.UtcNow;
        await _catalog.UpsertAsync(history, CancellationToken.None);
    }


    internal async Task ReconcileFinalizedAsync(
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "Backup reconciliation requires Windows.");

        cancellationToken.ThrowIfCancellationRequested();

        using var mutex =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        _recoveryGate.RequireSafeToStart();

        var history = await _catalog.GetByIdAsync(
            backupId,
            cancellationToken)
            ?? throw new InvalidOperationException(
                "Backup history record is missing.");

        var expectedPackageName =
            $"{backupId:N}{BackupStorageOptions.PackageExtension}";

        if (history.IsDeleted ||
            history.IsSuccessful ||
            history.Status != BackupStatus.InProgress.ToString() ||
            history.FailureCode != "StagingFinalizationPending" ||
            history.BackupFileName != expectedPackageName ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            history.FileSizeBytes is null or <= 0 ||
            string.IsNullOrWhiteSpace(history.Sha256Checksum) ||
            history.Sha256Checksum.Length != 64)
        {
            throw new InvalidOperationException(
                "Backup history is not eligible for reconciliation.");
        }

        var backupPath = _paths.CreateBackupPath(backupId);
        var expectedBackupName = Path.GetFileName(backupPath);

        var records = _journal.Inspect();

        var matches = records.Where(x =>
            string.Equals(
                x.BackupFileName,
                expectedBackupName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != SqlBackupJournalState.Finalized)
        {
            throw new InvalidOperationException(
                "A unique finalized journal record is required.");
        }

        var operationId = matches[0].OperationId;

        var execution = _journal.ReadExecutionIdentity(
            operationId)
            ?? throw new InvalidOperationException(
                "Persisted SQL execution identity is missing.");

        var termination = await _terminationGuard
            .ConfirmTerminationAsync(execution.ToSqlIdentity());

        if (termination.Status !=
            SqlBackupTerminationStatus.Confirmed)
        {
            throw new InvalidOperationException(
                "SQL backup termination is not confirmed.");
        }

        var staging = _stagingInspector.Inspect();

        if (staging.Entries.Any(x =>
            string.Equals(
                x.Name,
                expectedBackupName,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Plaintext backup still exists. " +
                "Catalog reconciliation is prohibited.");
        }

        await using (var package =
            await _storage.OpenReadAsync(
                backupId,
                cancellationToken))
        {
            if (!package.CanSeek ||
                package.Length != history.FileSizeBytes.Value ||
                !await _integrity.VerifySha256Async(
                    package,
                    history.Sha256Checksum,
                    cancellationToken))
            {
                throw new InvalidDataException(
                    "Encrypted backup package verification failed.");
            }
        }

        await using (var package =
            await _storage.OpenReadAsync(
                backupId,
                cancellationToken))
        {
            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                recoveryPassphrase: null,
                cancellationToken: cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();

        history.IsSuccessful = true;
        history.Status = BackupStatus.Completed.ToString();
        history.FailureCode = null;
        history.BackupCompletedAt = DateTime.UtcNow;
        history.UpdatedAt = DateTime.UtcNow;

        await _catalog.UpsertAsync(
            history,
            CancellationToken.None);
    }

}
