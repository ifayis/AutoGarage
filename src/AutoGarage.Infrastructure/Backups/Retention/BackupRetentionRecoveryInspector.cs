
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
    bool QuarantinePackageExists,
    bool RequiresManualReview,
    string Message);

internal sealed class BackupRetentionRecoveryInspector
{
    private readonly BackupRetentionJournal _journal;
    private readonly BackupRetentionCatalogReader _catalog;
    private readonly IBackupStorageService _storage;
    private readonly BackupRetentionQuarantinePaths _quarantinePaths;


    public BackupRetentionRecoveryInspector(
        BackupRetentionJournal journal,
        BackupRetentionCatalogReader catalog,
        IBackupStorageService storage,
        BackupRetentionQuarantinePaths quarantinePaths)
    {
        _journal = journal
            ?? throw new ArgumentNullException(nameof(journal));

        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));

        _storage = storage
            ?? throw new ArgumentNullException(nameof(storage));

        _quarantinePaths = quarantinePaths
            ?? throw new ArgumentNullException(nameof(quarantinePaths));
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

            var quarantinePath =
                _quarantinePaths.GetQuarantinePath(
                    record.BackupHistoryId);

            bool quarantinePackageExists;

            try
            {
                var attributes = File.GetAttributes(quarantinePath);

                if ((attributes & FileAttributes.ReparsePoint) != 0 ||
                    (attributes & FileAttributes.Directory) != 0)
                {
                    throw new InvalidDataException(
                        "Unsafe retention quarantine entry detected.");
                }

                using var file = new FileStream(
                    quarantinePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read);

                quarantinePackageExists = true;
            }
            catch (FileNotFoundException)
            {
                quarantinePackageExists = false;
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

                "RolledBack" =>
                    "Journal reports rollback. " +
                    "Primary package and catalog require verification.",

                "RollingBack" =>
                    "Rollback was initiated. Package locations " +
                    "and catalog require recovery verification.",
               
                _ => throw new InvalidDataException(
                    "Unknown retention recovery state.")
            };

            var assessment = new BackupRetentionRecoveryAssessment(
                record.OperationId,
                record.BackupHistoryId,
                record.State,
                history is not null,
                history?.IsDeleted == true,
                packageExists,
                quarantinePackageExists,
                RequiresManualReview: true,
                message);

            var classification = ClassifyRecoveryState(assessment);

            results.Add(assessment with
            {
                Message = message + " Classification: " + classification
            });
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


            if (assessment.PackageExists ||
                assessment.QuarantinePackageExists)
            {
                return false;
            }
        }

        return true;
    }

    internal static string ClassifyRecoveryState(
        BackupRetentionRecoveryAssessment assessment)
    {
        ArgumentNullException.ThrowIfNull(assessment);

        if (!assessment.CatalogRecordExists)
        {
            return "MissingCatalogRecord";
        }

        if (assessment.PackageExists &&
            assessment.QuarantinePackageExists)
        {
            return "DuplicatePackageLocations";
        }

        return assessment.JournalState switch
        {
            "Prepared"
                when assessment.PackageExists &&
                     !assessment.QuarantinePackageExists &&
                     !assessment.CatalogMarkedDeleted
                => "PreparedSourcePresent",

            "Deleting"
                when assessment.PackageExists &&
                     !assessment.QuarantinePackageExists &&
                     !assessment.CatalogMarkedDeleted
                => "DeletingSourcePresent",

            "Deleting"
                when !assessment.PackageExists &&
                     assessment.QuarantinePackageExists &&
                     !assessment.CatalogMarkedDeleted
                => "DeletingQuarantinePresent",

            "Completed"
                when !assessment.PackageExists &&
                     !assessment.QuarantinePackageExists &&
                     assessment.CatalogMarkedDeleted
                => "CompletedConsistent",

            "RolledBack"
                when assessment.PackageExists &&
                     !assessment.QuarantinePackageExists &&
                     !assessment.CatalogMarkedDeleted
                => "RolledBackConsistent",


            "RollingBack"
                when !assessment.PackageExists &&
                     assessment.QuarantinePackageExists &&
                     !assessment.CatalogMarkedDeleted
                => "RollingBackQuarantinePresent",

            "RollingBack"
                when assessment.PackageExists &&
                     !assessment.QuarantinePackageExists &&
                     !assessment.CatalogMarkedDeleted
                => "RollingBackSourcePresent",

            _ => "ManualInvestigationRequired"
        };
    }
}
