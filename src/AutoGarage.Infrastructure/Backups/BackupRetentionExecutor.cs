
using AutoGarage.Infrastructure.Backups.Retention;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups;

internal sealed record BackupRetentionExecutionResult(
    Guid BackupHistoryId,
    bool Eligible,
    bool Executed,
    string Message);

internal sealed class BackupRetentionExecutor
{
    private readonly BackupRetentionSafetyInspector _inspector;
    private readonly BackupRetentionJournal _journal;
    private readonly BackupRetentionRecoveryInspector _recoveryInspector;
    private readonly BackupRetentionQuarantinePaths _quarantinePaths;
    private readonly BackupRetentionMovePreflight _movePreflight;
    private readonly BackupRetentionHandleBoundMove _handleBoundMove;


    public BackupRetentionExecutor(
        BackupRetentionSafetyInspector inspector,
        BackupRetentionJournal journal,
        BackupRetentionRecoveryInspector recoveryInspector,
        BackupRetentionQuarantinePaths quarantinePaths,
        BackupRetentionMovePreflight movePreflight,
        BackupRetentionHandleBoundMove handleBoundMove)
    {
        _inspector = inspector
            ?? throw new ArgumentNullException(nameof(inspector));

        _journal = journal
            ?? throw new ArgumentNullException(nameof(journal));

        _recoveryInspector = recoveryInspector
            ?? throw new ArgumentNullException(nameof(recoveryInspector));

        _quarantinePaths = quarantinePaths
            ?? throw new ArgumentNullException(nameof(quarantinePaths));

        _movePreflight = movePreflight
            ?? throw new ArgumentNullException(nameof(movePreflight));

        _handleBoundMove = handleBoundMove
            ?? throw new ArgumentNullException(nameof(handleBoundMove));
    }

    internal async Task<string?> GetRetentionBlockReasonUnderLockAsync(
    CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var assessments =
            await _recoveryInspector.InspectUnderLockAsync(
                cancellationToken);

        foreach (var assessment in assessments)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (assessment.JournalState != "Completed")
            {
                return
                    "An unresolved retention operation exists. " +
                    "Manual recovery verification is required.";
            }

            if (!assessment.CatalogRecordExists ||
                !assessment.CatalogMarkedDeleted ||
                assessment.PackageExists ||
                assessment.QuarantinePackageExists)
            {
                return
                    "A completed retention journal does not " +
                    "match the catalog or primary package state.";
            }
        }

        return null;
    }

    public async Task<BackupRetentionExecutionResult>
        ExecuteDryRunAsync(
            Guid backupId,
            CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var retentionBlockReason =
            await GetRetentionBlockReasonUnderLockAsync(
                cancellationToken);

        if (retentionBlockReason is not null)
        {
            return new BackupRetentionExecutionResult(
                backupId,
                Eligible: false,
                Executed: false,
                Message: retentionBlockReason);
        }

        var quarantinePath =
            _quarantinePaths.GetQuarantinePath(backupId);

        var quarantineDirectory =
            Path.GetDirectoryName(quarantinePath)
            ?? throw new InvalidOperationException(
                "Invalid retention quarantine directory.");

        var quarantineEntries = Directory.GetFileSystemEntries(
            quarantineDirectory,
            "*",
            SearchOption.TopDirectoryOnly);

        if (quarantineEntries.Length != 0)
        {
            return new BackupRetentionExecutionResult(
                backupId,
                Eligible: false,
                Executed: false,
                Message:
                    "Retention quarantine is not empty. " +
                    "Existing entries require recovery inspection.");
        }

        var inspection = await _inspector.InspectUnderLockAsync(
            backupId,
            cancellationToken);

        if (!inspection.Passed)
        {
            return new BackupRetentionExecutionResult(
                backupId,
                Eligible: false,
                Executed: false,
                Message: inspection.Reason);
        }

        return new BackupRetentionExecutionResult(
            backupId,
            Eligible: true,
            Executed: false,
            Message:
                "Retention inspection passed. " +
                "Dry-run only. No package or journal was modified.");
    }


    internal async Task<BackupRetentionExecutionResult>
        ExecuteQuarantineAsync(
            Guid backupId,
            CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        if (_journal.Inspect().Count != 0)
        {
            return new BackupRetentionExecutionResult(
                backupId,
                Eligible: false,
                Executed: false,
                Message: "Existing retention journal requires review.");
        }

        var quarantinePath =
            _quarantinePaths.GetQuarantinePath(backupId);

        var quarantineDirectory =
            Path.GetDirectoryName(quarantinePath)
            ?? throw new InvalidOperationException(
                "Invalid retention quarantine directory.");

        if (Directory.EnumerateFileSystemEntries(
                quarantineDirectory).Any())
        {
            return new BackupRetentionExecutionResult(
                backupId,
                Eligible: false,
                Executed: false,
                Message: "Retention quarantine is not empty.");
        }

        var inspection =
            await _inspector.InspectUnderLockAsync(
                backupId,
                cancellationToken);

        if (!inspection.Passed)
        {
            return new BackupRetentionExecutionResult(
                backupId,
                Eligible: false,
                Executed: false,
                Message: inspection.Reason);
        }

        var expectedIdentity =
            _movePreflight.Verify(backupId);

        cancellationToken.ThrowIfCancellationRequested();

        var operation = _journal.Prepare(backupId);

        _journal.MarkDeleting(operation.OperationId);

        _handleBoundMove.MoveVerified(
            backupId,
            expectedIdentity);

        return new BackupRetentionExecutionResult(
            backupId,
            Eligible: true,
            Executed: true,
            Message:
                "Package moved into quarantine. " +
                "Retention operation remains in Deleting state " +
                "until explicit recovery reconciliation.");
    }

}
