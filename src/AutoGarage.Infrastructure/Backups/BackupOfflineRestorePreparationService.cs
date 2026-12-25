
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;
using static AutoGarage.Infrastructure.Backups.BackupCreationWorkflow;

namespace AutoGarage.Infrastructure.Backups;

public sealed class BackupOfflineRestorePreparationService
{
    private readonly BackupRestorePreflightService _preflight;
    private readonly IBackupStorageService _storage;
    private readonly IBackupEncryptionService _encryption;
    private readonly ISqlServerBackupService _sql;
    private readonly SqlBackupPathValidator _paths;
    private readonly SqlBackupConnectionFactory _connectionFactory;
    private readonly OfflineRestoreJournal _journal;
    private readonly IBackupCreationWorkflow _backupCreation;
    private readonly IBackupCatalogService _catalog;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RestoreAuthorizationStore _authorizationStore;
    private readonly PostRestoreVerificationService _postRestoreVerification;
    private readonly SqlBackupHandleBoundDeletion _stagingDeletion;
    private readonly SqlStagingRecoveryInspector _stagingInspector;
    private readonly SqlBackupWindowsFileIdentityReader _identityReader = new();

    public BackupOfflineRestorePreparationService(
        BackupRestorePreflightService preflight,
        IBackupStorageService storage,
        IBackupEncryptionService encryption,
        ISqlServerBackupService sql,
        SqlBackupPathValidator paths,
        SqlBackupConnectionFactory connectionFactory,
        OfflineRestoreJournal journal,
        IBackupCreationWorkflow backupCreation,
        IBackupCatalogService catalog,
        RestoreAuthorizationStore authorizationStore,
        PostRestoreVerificationService postRestoreVerification,
        IServiceScopeFactory scopeFactory,
        BackupStorageOptions storageOptions)
    {
        _preflight = preflight;
        _storage = storage;
        _encryption = encryption;
        _sql = sql;
        _paths = paths;
        _connectionFactory = connectionFactory;
        _journal = journal;
        _backupCreation = backupCreation
            ?? throw new ArgumentNullException(nameof(backupCreation));
        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));
        _authorizationStore = authorizationStore
            ?? throw new ArgumentNullException(nameof(authorizationStore));
        _postRestoreVerification = postRestoreVerification
            ?? throw new ArgumentNullException(nameof(postRestoreVerification));
        _scopeFactory = scopeFactory
            ?? throw new ArgumentNullException(nameof(scopeFactory));
        ArgumentNullException.ThrowIfNull(storageOptions);
        _stagingDeletion = new SqlBackupHandleBoundDeletion(
            storageOptions.SqlStagingDirectory);
        _stagingInspector = new SqlStagingRecoveryInspector(
            storageOptions.SqlStagingDirectory);
    }

    public async Task ExecuteOfflineAsync(
        Guid backupId,
        Guid authorizationId,
        RestoreBackupRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid backup ID is required.",
                nameof(backupId));
        }

        if (authorizationId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid restore authorization ID is required.",
                nameof(authorizationId));
        }

        if (!request.ConfirmRestore)
        {
            throw new InvalidOperationException(
                "Explicit restore confirmation is required.");
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Offline restoration requires Windows.");
        }

        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") != "1")
        {
            throw new InvalidOperationException(
                "Offline restore mode is not enabled.");
        }

        var targetDatabase = _connectionFactory.DatabaseName;

        if (targetDatabase is not (
            "AutoGarage_BackupTests" or
            "AutoGarage_RestoreTests"))
        {
            throw new InvalidOperationException(
                "Production database restoration is disabled.");
        }

        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1")
        {
            throw new InvalidOperationException(
                "An explicitly enabled isolated restore " +
                "test environment is required.");
        }

        if (_backupCreation is not IPreRestoreBackupCreationWorkflow)
        {
            throw new InvalidOperationException(
                "The protected pre-restore backup workflow " +
                "is unavailable.");
        }

        if (_journal.Inspect() is not null)
        {
            throw new InvalidOperationException(
                "An existing restore journal requires review " +
                "or archival before restoration.");
        }

        _stagingInspector.RequireEmptyStaging();

        var verification =
            await _preflight.ValidateForAuthorizationAsync(
                backupId,
                request,
                cancellationToken);

        var expectedPlaintextHash =
            verification.PlaintextHash;

        cancellationToken.ThrowIfCancellationRequested();

        await _authorizationStore.ConsumeAsync(
            authorizationId,
            backupId,
            verification.PackageSha256,
            cancellationToken);

        var operation = _journal.Begin(
            backupId,
            _connectionFactory.DatabaseName);

        var executing = false;

        var failureStage = "StagingPathValidation";

        try
        {
            var plaintextPath = _paths.ValidateForCreation(
                _paths.CreateBackupPath(backupId));

            failureStage = "RecoveryBackupCreation";

            var recoveryRecord = await CreateRecoveryBackupAsync(
                operation.OperationId,
                backupId,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            failureStage = "BackupDecryption";

            await using (var source =
                await _storage.OpenReadAsync(
                    backupId,
                    cancellationToken))
            {
                await using var destination = new FileStream(
                    plaintextPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    BackupStorageOptions.BufferSize,
                    FileOptions.Asynchronous |
                    FileOptions.SequentialScan);

                await _encryption.DecryptAsync(
                    source,
                    destination,
                    request.RecoveryPassphrase,
                    cancellationToken);

                await destination.FlushAsync(cancellationToken);
                destination.Flush(flushToDisk: true);
            }

            failureStage = "StagingIntegrityVerification";

            SqlBackupWindowsFileIdentity verifiedStagingIdentity;

            int previousRestoreHistoryId;

            RestoreCatalogSnapshot catalogSnapshot;

            await using (var protectedBackup = new FileStream(
                plaintextPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                BackupStorageOptions.BufferSize,
                FileOptions.Asynchronous |
                FileOptions.SequentialScan))
            {
                if (protectedBackup.Length == 0)
                {
                    throw new InvalidDataException(
                        "Decrypted SQL backup is empty.");
                }

                protectedBackup.Position = 0;

                var stagedPlaintextHash =
                    await SHA256.HashDataAsync(
                        protectedBackup,
                        cancellationToken);

                if (!CryptographicOperations.FixedTimeEquals(
                        expectedPlaintextHash,
                        stagedPlaintextHash))
                {
                    throw new InvalidDataException(
                        "Staged SQL backup integrity verification failed. " +
                        "The staged backup does not match the " +
                        "authenticated restore package.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                failureStage = "StagingIdentityCapture";

                verifiedStagingIdentity = _identityReader.Read(
                    protectedBackup.SafeFileHandle);

                failureStage = "SqlBackupVerification";

                var selectedBackupSetGuid =
                    await _sql.VerifyAndGetBackupSetGuidAsync(
                        plaintextPath,
                        cancellationToken);

                if (selectedBackupSetGuid == Guid.Empty)
                {
                    throw new InvalidDataException(
                        "Verified SQL backup set identity is missing.");
                }

                failureStage = "RestoreCatalogSnapshotCapture";

                catalogSnapshot =
                    await CaptureRestoreCatalogAsync(
                        recoveryRecord,
                        backupId,
                        selectedBackupSetGuid,
                        verification.PackageSha256,
                        cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                failureStage = "RestoreHistoryBaseline";

                previousRestoreHistoryId =
                    await _postRestoreVerification
                        .CaptureRestoreHistoryIdAsync(
                            cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                failureStage = "JournalExecutionTransition";

                _journal.MarkExecuting(
                    operation.OperationId,
                    selectedBackupSetGuid);

                executing = true;

                failureStage = "JournalBackupIdentityVerification";

                var executingRecord = _journal.Inspect()
                    ?? throw new InvalidOperationException(
                        "Restore journal disappeared before execution.");

                if (executingRecord.OperationId != operation.OperationId ||
                    executingRecord.BackupHistoryId != backupId ||
                    executingRecord.State != "Executing" ||
                    executingRecord.SelectedBackupSetGuid !=
                        selectedBackupSetGuid ||
                    !string.Equals(
                        executingRecord.TargetDatabase,
                        _connectionFactory.DatabaseName,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Persisted SQL backup identity verification failed. " +
                        "Database restoration is blocked.");
                }

                failureStage = "RestoreCatalogSnapshotRevalidation";

                if (executingRecord.RecoveryBackupId
                        is not Guid executingRecoveryId ||
                    executingRecoveryId == Guid.Empty ||
                    executingRecoveryId != recoveryRecord.RecoveryBackupId ||
                    executingRecord.RecoveryPackageSizeBytes !=
                        recoveryRecord.RecoveryPackageSizeBytes ||
                    !string.Equals(
                        executingRecord.RecoveryPackageSha256,
                        recoveryRecord.RecoveryPackageSha256,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        "Recovery evidence changed before SQL restoration.");
                }

                var currentServerName =
                    await _connectionFactory.GetVerifiedServerIdentityAsync(
                        cancellationToken);

                var persistedSnapshot =
                    RestoreCatalogSnapshotStore.ReadVerified(
                        operation.OperationId,
                        currentServerName,
                        _connectionFactory.DatabaseName,
                        backupId,
                        executingRecoveryId,
                        selectedBackupSetGuid);

                if (persistedSnapshot != catalogSnapshot)
                {
                    throw new InvalidDataException(
                        "Protected catalog snapshot changed before " +
                        "SQL restoration.");
                }

                if (_journal.Inspect() != executingRecord)
                {
                    throw new InvalidDataException(
                        "Restore journal changed during snapshot revalidation.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                failureStage = "RestoreCommandCheckpoint";

                _journal.RecordExecutionCheckpoint(
                    operation.OperationId,
                    "RestoreCommandPending",
                    previousRestoreHistoryId);

                failureStage = "SqlDatabaseRestore";

                await _sql.RestoreAsync(
                    plaintextPath,
                    CancellationToken.None);

                failureStage = "RestoreCommandReturnCheckpoint";

                _journal.RecordExecutionCheckpoint(
                    operation.OperationId,
                    "RestoreCommandReturned",
                    previousRestoreHistoryId);

                failureStage = "PostRestoreDatabaseVerification";

                await _postRestoreVerification.VerifyAsync(
                    previousRestoreHistoryId,
                    selectedBackupSetGuid,
                    CancellationToken.None);

                failureStage = "DatabaseVerificationCheckpoint";

                _journal.RecordExecutionCheckpoint(
                    operation.OperationId,
                    "DatabaseVerified",
                    previousRestoreHistoryId);

                failureStage = "RestoreStreamClosure";
            }

            failureStage = "StagingCleanupPathValidation";

            var validatedCleanupPath =
                _paths.ValidateExisting(plaintextPath);

            var expectedCleanupPath =
                _paths.CreateBackupPath(backupId);

            if (!string.Equals(
                    validatedCleanupPath,
                    expectedCleanupPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Restore staging cleanup path does not " +
                    "match the selected backup identity.");
            }

            failureStage = "PlaintextStagingCleanup";

            _stagingDeletion.DeleteVerified(
                validatedCleanupPath,
                verifiedStagingIdentity);

            failureStage = "StagingCleanupVerification";

            _stagingInspector.RequireEmptyStaging();

            failureStage = "StagingCleanupCheckpoint";

            _journal.RecordExecutionCheckpoint(
                operation.OperationId,
                "StagingCleaned",
                previousRestoreHistoryId);

            failureStage = "CatalogReconciliation";

            await ReconcileRestoreCatalogAsync(
                operation.OperationId,
                catalogSnapshot,
                request.RecoveryPassphrase,
                CancellationToken.None);

            failureStage = "CatalogReconciliationVerification";

            var reconciledRecord = _journal.Inspect()
                ?? throw new InvalidOperationException(
                    "Restore journal disappeared after reconciliation.");

            if (reconciledRecord.OperationId != operation.OperationId ||
                reconciledRecord.State != "Executing" ||
                reconciledRecord.LastCheckpoint != "CatalogReconciled" ||
                reconciledRecord.BackupHistoryId != backupId ||
                reconciledRecord.SelectedBackupSetGuid !=
                    catalogSnapshot.SelectedBackupSetGuid ||
                reconciledRecord.RecoveryBackupId !=
                    catalogSnapshot.Recovery?.BackupHistoryId ||
                reconciledRecord.PreviousRestoreHistoryId !=
                    previousRestoreHistoryId ||
                reconciledRecord.FailureStage is not null ||
                reconciledRecord.FailedAtUtc.HasValue)
            {
                throw new InvalidDataException(
                    "Catalog reconciliation checkpoint verification failed.");
            }

            failureStage = "JournalCompletion";

            _journal.MarkCompleted(operation.OperationId);
        }
        catch (Exception restoreException)
        {
            try
            {
                _journal.MarkRequiresReview(
                    operation.OperationId,
                    executing ? "Executing" : "Preparing",
                    failureStage);
            }
            catch (Exception journalException)
            {
                throw new AggregateException(
                    "Restore operation failed and recovery " +
                    "journal update also failed.",
                    restoreException,
                    journalException);
            }

            throw;
        }
    }

    private async Task ReconcileRestoreCatalogAsync(
    Guid operationId,
    RestoreCatalogSnapshot catalogSnapshot,
    string? recoveryPassphrase,
    CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalogSnapshot);

        if (operationId == Guid.Empty ||
            catalogSnapshot.OperationId != operationId ||
            catalogSnapshot.Selected is null ||
            catalogSnapshot.Recovery is null)
        {
            throw new InvalidDataException(
                "Invalid catalog reconciliation identity.");
        }

        if (_connectionFactory.DatabaseName is not (
                "AutoGarage_BackupTests" or
                "AutoGarage_RestoreTests") ||
            catalogSnapshot.TargetDatabase !=
                _connectionFactory.DatabaseName)
        {
            throw new InvalidOperationException(
                "Production catalog reconciliation is disabled.");
        }

        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") != "1" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1")
        {
            throw new InvalidOperationException(
                "Isolated offline operation is required.");
        }

        using var mutex =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var record = _journal.Inspect()
            ?? throw new InvalidOperationException(
                "Restore journal is missing before reconciliation.");

        if (record.OperationId != operationId ||
            record.State != "Executing" ||
            record.LastCheckpoint != "StagingCleaned" ||
            record.CheckpointAtUtc is null ||
            record.FailureStage is not null ||
            record.FailedAtUtc.HasValue ||
            record.TargetDatabase !=
                _connectionFactory.DatabaseName ||
            record.PreviousRestoreHistoryId is null or < 0 ||
            record.SelectedBackupSetGuid is not Guid backupSetGuid ||
            backupSetGuid == Guid.Empty ||
            record.RecoveryBackupId is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            recoveryId == record.BackupHistoryId ||
            record.BackupHistoryId !=
                catalogSnapshot.Selected.BackupHistoryId ||
            recoveryId !=
                catalogSnapshot.Recovery.BackupHistoryId)
        {
            throw new InvalidDataException(
                "Restore checkpoint is not eligible for reconciliation.");
        }

        _stagingInspector.RequireEmptyStaging();

        var verifiedServerName =
            await _connectionFactory.GetVerifiedServerIdentityAsync(
                cancellationToken);

        var persisted =
            RestoreCatalogSnapshotStore.ReadVerified(
                operationId,
                verifiedServerName,
                _connectionFactory.DatabaseName,
                record.BackupHistoryId,
                recoveryId,
                backupSetGuid);

        if (persisted != catalogSnapshot)
        {
            throw new InvalidDataException(
                "Protected catalog snapshot changed after restoration.");
        }

        await using var selectedPackage =
            await _storage.OpenReadAsync(
                record.BackupHistoryId,
                cancellationToken);

        await using var recoveryPackage =
            await _storage.OpenReadAsync(
                recoveryId,
                cancellationToken);

        await VerifyReconciliationPackageAsync(
            catalogSnapshot.Selected,
            selectedPackage,
            recoveryPassphrase,
            cancellationToken);

        await VerifyReconciliationPackageAsync(
            catalogSnapshot.Recovery,
            recoveryPackage,
            recoveryPassphrase: null,
            cancellationToken: cancellationToken);

        await _postRestoreVerification.VerifyAsync(
            record.PreviousRestoreHistoryId.Value,
            backupSetGuid,
            cancellationToken);

        _stagingInspector.RequireEmptyStaging();

        if (_journal.Inspect() != record)
        {
            throw new InvalidDataException(
                "Restore journal changed during reconciliation checks.");
        }

        var action = await RestoreCatalogTransaction.ExecuteAsync(
            _scopeFactory,
            _journal,
            record,
            catalogSnapshot,
            cancellationToken);

        if (action is not (
            RestoreCatalogAction.None or
            RestoreCatalogAction.CompleteSelectedAndInsertRecovery))
        {
            throw new InvalidOperationException(
                "Unexpected catalog reconciliation result.");
        }

        if (_journal.Inspect() != record)
        {
            throw new InvalidDataException(
                "Restore journal changed after catalog transaction.");
        }

        _stagingInspector.RequireEmptyStaging();

        _journal.RecordCatalogReconciled(record);
    }

    private async Task VerifyReconciliationPackageAsync(
    RestoreCatalogEntry entry,
    Stream package,
    string? recoveryPassphrase,
    CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(package);

        if (entry.BackupHistoryId == Guid.Empty ||
            entry.FileSizeBytes <= 0 ||
            !entry.IsProtected ||
            string.IsNullOrWhiteSpace(entry.Sha256Checksum) ||
            entry.Sha256Checksum.Length != 64 ||
            !entry.Sha256Checksum.All(Uri.IsHexDigit))
        {
            throw new InvalidDataException(
                "Invalid reconciliation package metadata.");
        }

        var expectedFileName =
            $"{entry.BackupHistoryId:N}" +
            BackupStorageOptions.PackageExtension;

        if (!string.Equals(
                entry.BackupFileName,
                expectedFileName,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Reconciliation package name mismatch.");
        }

        if (!package.CanRead ||
            !package.CanSeek ||
            package.Length != entry.FileSizeBytes)
        {
            throw new InvalidDataException(
                "Reconciliation package size mismatch.");
        }

        package.Position = 0;

        var actualHash = await SHA256.HashDataAsync(
            package,
            cancellationToken);

        var expectedHash = Convert.FromHexString(
            entry.Sha256Checksum);

        if (!CryptographicOperations.FixedTimeEquals(
                actualHash,
                expectedHash))
        {
            throw new InvalidDataException(
                "Reconciliation package checksum mismatch.");
        }

        package.Position = 0;

        await _encryption.DecryptAsync(
            package,
            Stream.Null,
            recoveryPassphrase,
            cancellationToken);

        if (package.Position != package.Length ||
            package.Length != entry.FileSizeBytes)
        {
            throw new InvalidDataException(
                "Reconciliation package content is incomplete.");
        }
    }

    private async Task<RestoreCatalogSnapshot>
    CaptureRestoreCatalogAsync(
        OfflineRestoreRecord recoveryRecord,
        Guid selectedBackupId,
        Guid selectedBackupSetGuid,
        string verifiedSelectedChecksum,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recoveryRecord);

        cancellationToken.ThrowIfCancellationRequested();

        if (recoveryRecord.OperationId == Guid.Empty ||
            selectedBackupId == Guid.Empty ||
            selectedBackupSetGuid == Guid.Empty ||
            recoveryRecord.BackupHistoryId != selectedBackupId ||
            recoveryRecord.RecoveryBackupId is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            recoveryId == selectedBackupId ||
            recoveryRecord.State != "Preparing" ||
            recoveryRecord.SelectedBackupSetGuid.HasValue ||
            recoveryRecord.FailureStage is not null ||
            recoveryRecord.FailedAtUtc.HasValue ||
            recoveryRecord.TargetDatabase !=
                _connectionFactory.DatabaseName)
        {
            throw new InvalidDataException(
                "Invalid restore journal for catalog capture.");
        }

        if (_connectionFactory.DatabaseName is not (
                "AutoGarage_BackupTests" or
                "AutoGarage_RestoreTests"))
        {
            throw new InvalidOperationException(
                "Production database restoration is disabled.");
        }

        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") != "1" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1")
        {
            throw new InvalidOperationException(
                "Isolated offline restore permissions are required.");
        }

        var current = _journal.Inspect()
            ?? throw new InvalidOperationException(
                "Restore journal is missing during catalog capture.");

        if (current != recoveryRecord)
        {
            throw new InvalidDataException(
                "Restore journal changed before catalog capture.");
        }

        var verifiedServerName =
            await _connectionFactory.GetVerifiedServerIdentityAsync(
                cancellationToken);

        var selected = await _catalog.GetByIdAsync(
            selectedBackupId,
            cancellationToken)
            ?? throw new InvalidDataException(
                "Selected backup catalog record is missing.");

        var recovery = await _catalog.GetByIdAsync(
            recoveryId,
            cancellationToken)
            ?? throw new InvalidDataException(
                "Recovery backup catalog record is missing.");

        var snapshot = RestoreCatalogSnapshot.Create(
            recoveryRecord,
            selected,
            recovery,
            verifiedServerName,
            _connectionFactory.DatabaseName,
            selectedBackupSetGuid,
            verifiedSelectedChecksum);

        cancellationToken.ThrowIfCancellationRequested();

        if (_journal.Inspect() != recoveryRecord)
        {
            throw new InvalidDataException(
                "Restore journal changed during catalog capture.");
        }

        RestoreCatalogSnapshotStore.SaveVerified(snapshot);

        cancellationToken.ThrowIfCancellationRequested();

        var latestSelected = await _catalog.GetByIdAsync(
            selectedBackupId,
            cancellationToken)
            ?? throw new InvalidDataException(
                "Selected backup disappeared after catalog capture.");

        var latestRecovery = await _catalog.GetByIdAsync(
            recoveryId,
            cancellationToken)
            ?? throw new InvalidDataException(
                "Recovery backup disappeared after catalog capture.");

        var latestSnapshot = RestoreCatalogSnapshot.Create(
            recoveryRecord,
            latestSelected,
            latestRecovery,
            verifiedServerName,
            _connectionFactory.DatabaseName,
            selectedBackupSetGuid,
            verifiedSelectedChecksum);

        if (latestSnapshot.Selected != snapshot.Selected ||
            latestSnapshot.Recovery != snapshot.Recovery ||
            _journal.Inspect() != recoveryRecord)
        {
            throw new InvalidDataException(
                "Backup catalog or restore journal changed " +
                "during snapshot persistence.");
        }

        return snapshot;
    }

    private async Task<OfflineRestoreRecord> CreateRecoveryBackupAsync(
        Guid operationId,
        Guid selectedBackupId,
        CancellationToken cancellationToken)
    {
        if (_backupCreation is not
            IPreRestoreBackupCreationWorkflow recoveryWorkflow)
        {
            throw new InvalidOperationException(
                "The protected pre-restore backup workflow " +
                "is unavailable.");
        }

        var result = await recoveryWorkflow.CreatePreRestoreAsync(
            selectedBackupId,
            cancellationToken);

        if (result.BackupHistoryId == Guid.Empty ||
            result.BackupHistoryId == selectedBackupId ||
            result.Status != BackupStatus.Completed ||
            result.FailureCode is not null)
        {
            throw new InvalidOperationException(
                "Pre-restore recovery backup is incomplete " +
                "or conflicts with the selected restore backup.");
        }

        var history = await _catalog.GetByIdAsync(
            result.BackupHistoryId,
            cancellationToken);

        if (history is null ||
            history.IsDeleted ||
            history.BackupHistoryId != result.BackupHistoryId ||
            !string.Equals(
                history.BackupType,
                BackupType.PreRestore.ToString(),
                StringComparison.Ordinal) ||
            !history.IsSuccessful ||
            !history.IsProtected || 
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            history.Status != BackupStatus.Completed.ToString() ||
            history.FailureCode is not null ||
            history.FileSizeBytes is null or <= 0 ||
            string.IsNullOrWhiteSpace(history.Sha256Checksum))
        {
            throw new InvalidOperationException(
                "Recovery backup catalog verification failed.");
        }

        var expectedName =
            $"{result.BackupHistoryId:N}" +
            BackupStorageOptions.PackageExtension;

        if (!string.Equals(
            history.BackupFileName,
            expectedName,
            StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Recovery backup filename mismatch.");
        }

        await using var package =
            await _storage.OpenReadAsync(
                result.BackupHistoryId,
                cancellationToken);

        if (!package.CanRead)
        {
            throw new InvalidDataException(
                "Recovery package cannot be read.");
        }

        var digest = await SHA256.HashDataAsync(
            package,
            cancellationToken);

        var actualSha256 =
            Convert.ToHexString(digest);

        if (!string.Equals(
            actualSha256,
            history.Sha256Checksum,
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Recovery package SHA-256 mismatch.");
        }

        if (!package.CanSeek ||
            package.Length != history.FileSizeBytes.Value)
        {
            throw new InvalidDataException(
                "Recovery package size mismatch.");
        }

        package.Position = 0;

        await _encryption.DecryptAsync(
            package,
            Stream.Null,
            recoveryPassphrase: null,
            cancellationToken: cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        _journal.RecordRecoveryBackup(
            operationId,
            result.BackupHistoryId,
            actualSha256,
            history.FileSizeBytes.Value);

        var recorded = _journal.Inspect()
            ?? throw new InvalidOperationException(
                "Restore journal is missing after recording " +
                "recovery evidence.");

        if (recorded.OperationId != operationId ||
            recorded.BackupHistoryId != selectedBackupId ||
            recorded.RecoveryBackupId != result.BackupHistoryId ||
            recorded.State != "Preparing" ||
            recorded.RecoveryPackageSizeBytes !=
                history.FileSizeBytes.Value ||
            !string.Equals(
                recorded.TargetDatabase,
                _connectionFactory.DatabaseName,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                recorded.RecoveryPackageSha256,
                actualSha256,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Persisted recovery evidence does not match " +
                "the verified recovery backup.");
        }
        return recorded;
    }
}
