
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups;

internal sealed class BackupCreationWorkflow
    : IBackupCreationWorkflow
{
    private readonly BackupPackageCreationService _packageCreation;
    private readonly SqlBackupPackageFinalizer _finalizer;

    public BackupCreationWorkflow(
        BackupPackageCreationService packageCreation,
        SqlBackupPackageFinalizer finalizer)
    {
        _packageCreation = packageCreation
            ?? throw new ArgumentNullException(
                nameof(packageCreation));

        _finalizer = finalizer
            ?? throw new ArgumentNullException(
                nameof(finalizer));
    }

    public async Task<BackupOperationResponse> CreateAsync(
        CreateBackupRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var result = await _packageCreation.CreatePackageAsync(
            request,
            cancellationToken);

        return await FinalizePackageAsync(
            result,
            cancellationToken);
    }

    internal async Task<BackupOperationResponse> CreateScheduledAsync(
        CreateBackupRequest request,
        Guid intendedBackupHistoryId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (intendedBackupHistoryId == Guid.Empty)
        {
            throw new ArgumentException(
                "Intended backup history ID is required.",
                nameof(intendedBackupHistoryId));
        }

        cancellationToken.ThrowIfCancellationRequested();


        var result = await _packageCreation.CreatePackageAsync(
            request,
            intendedBackupHistoryId,
            BackupType.Automatic,
            cancellationToken);

        if (result.BackupHistoryId != intendedBackupHistoryId)
        {
            throw new InvalidOperationException(
                "Created backup ID does not match " +
                "the intended scheduled backup ID.");
        }

        return await FinalizePackageAsync(
            result,
            cancellationToken);
    }

    private async Task<BackupOperationResponse> FinalizePackageAsync(
        BackupOperationResponse result,
        CancellationToken cancellationToken)
    {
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