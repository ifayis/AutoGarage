
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups.Retention;

internal sealed record BackupRetentionRecoveryAssessment(
    Guid OperationId,
    Guid BackupHistoryId,
    string JournalState,
    bool CatalogRecordExists,
    bool CatalogMarkedDeleted,
    bool PackageExists,
    bool RequiresManualReview,
    string Message);

internal sealed class BackupRetentionRecoveryInspector
{
    private readonly BackupRetentionJournal _journal;
    private readonly BackupRetentionCatalogReader _catalog;
    private readonly IBackupStorageService _storage;

    public BackupRetentionRecoveryInspector(
        BackupRetentionJournal journal,
        BackupRetentionCatalogReader catalog,
        IBackupStorageService storage)
    {
        _journal = journal
            ?? throw new ArgumentNullException(nameof(journal));

        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));

        _storage = storage
            ?? throw new ArgumentNullException(nameof(storage));
    }


    public async Task<IReadOnlyList<BackupRetentionRecoveryAssessment>>
        InspectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        return await InspectUnderLockAsync(cancellationToken);
    }

    internal async Task<IReadOnlyList<BackupRetentionRecoveryAssessment>>
        InspectUnderLockAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var records = _journal.Inspect();
   
        var results =
            new List<BackupRetentionRecoveryAssessment>();

        foreach (var record in records)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var history = await _catalog.GetIncludingDeletedAsync(
                record.BackupHistoryId,
                cancellationToken);
            
            bool packageExists;

            try
            {
                await using var package =
                    await _storage.OpenReadAsync(
                        record.BackupHistoryId,
                        cancellationToken);

                packageExists = true;
            }
            catch (FileNotFoundException)
            {
                packageExists = false;
            }
            catch (DirectoryNotFoundException)
            {
                throw new InvalidOperationException(
                    "Backup storage directory is missing.");
            }

            var message = record.State switch
            {
                "Prepared" =>
                    "Retention was prepared but not completed. " +
                    "Preserve artifacts pending reconciliation.",

                "Deleting" =>
                    "Retention may have been interrupted. " +
                    "Package and catalog require reconciliation.",

                "Completed" =>
                    "Journal reports completion. " +
                    "Catalog and package state require verification.",

                _ => throw new InvalidDataException(
                    "Unknown retention recovery state.")
            };

            results.Add(new BackupRetentionRecoveryAssessment(
                record.OperationId,
                record.BackupHistoryId,
                record.State,
                history is not null,
                history?.IsDeleted == true,
                packageExists,
                RequiresManualReview: true,
                message));
        }

        return results;
    }


    internal async Task<bool> AreCompletedOperationsConsistentAsync(
        CancellationToken cancellationToken = default)
    {
        var assessments = await InspectAsync(cancellationToken);

        foreach (var assessment in assessments)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (assessment.JournalState != "Completed")
            {
                return false;
            }

            if (!assessment.CatalogRecordExists ||
                !assessment.CatalogMarkedDeleted)
            {
                return false;
            }

            if (assessment.PackageExists)
            {
                return false;
            }
        }

        return true;
    }

}
