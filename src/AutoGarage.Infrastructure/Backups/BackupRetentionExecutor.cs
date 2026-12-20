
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


    internal BackupRetentionExecutor(
        BackupRetentionSafetyInspector inspector,
        BackupRetentionJournal journal,
        BackupRetentionRecoveryInspector recoveryInspector)
    {
        _inspector = inspector
            ?? throw new ArgumentNullException(nameof(inspector));

        _journal = journal
            ?? throw new ArgumentNullException(nameof(journal));

        _recoveryInspector = recoveryInspector
            ?? throw new ArgumentNullException(nameof(recoveryInspector));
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


        var assessments =
            await _recoveryInspector.InspectUnderLockAsync(
                cancellationToken);

        foreach (var assessment in assessments)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (assessment.JournalState != "Completed")
            {
                return new BackupRetentionExecutionResult(
                    backupId,
                    Eligible: false,
                    Executed: false,
                    Message:
                        "An unresolved retention operation exists. " +
                        "Manual recovery verification is required.");
            }

            if (!assessment.CatalogRecordExists ||
                !assessment.CatalogMarkedDeleted ||
                assessment.PackageExists)
            {
                return new BackupRetentionExecutionResult(
                    backupId,
                    Eligible: false,
                    Executed: false,
                    Message:
                        "A completed retention journal does not " +
                        "match the catalog or primary package state.");
            }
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
}
