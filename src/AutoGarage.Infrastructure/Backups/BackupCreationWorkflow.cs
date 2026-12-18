
using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups;

internal sealed class BackupCreationWorkflow
{
    private readonly BackupPackageCreationService _packageCreation;
    private readonly SqlBackupPackageFinalizer _finalizer;

    internal BackupCreationWorkflow(
        BackupPackageCreationService packageCreation,
        SqlBackupPackageFinalizer finalizer)
    {
        _packageCreation = packageCreation ??
            throw new ArgumentNullException(nameof(packageCreation));

        _finalizer = finalizer ??
            throw new ArgumentNullException(nameof(finalizer));
    }

    internal async Task<BackupOperationResponse> CreateAsync(
        CreateBackupRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var result = await _packageCreation.CreatePackageAsync(
            request,
            cancellationToken);

        if (result.BackupHistoryId == Guid.Empty ||
            result.Status != BackupStatus.InProgress ||
            result.FailureCode != "StagingFinalizationPending")
        {
            throw new InvalidOperationException(
                "Backup package creation did not return " +
                "the expected finalization-pending state.");
        }

        await _finalizer.FinalizeAsync(
            result.BackupHistoryId,
            cancellationToken);

        return new BackupOperationResponse
        {
            BackupHistoryId = result.BackupHistoryId,
            Status = BackupStatus.Completed,
            FailureCode = null
        };
    }
}
