
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Enums;
using Microsoft.Extensions.Options;

namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed class BackupScheduledExecutionCoordinator
{
    private readonly IBackupScheduledRunRepository _runs;
    private readonly IBackupSettingsRepository _settings;
    private readonly BackupCreationWorkflow _workflow;
    private readonly BackupSchedulerOptions _options;

    public BackupScheduledExecutionCoordinator(
        IBackupScheduledRunRepository runs,
        IBackupSettingsRepository settings,
        BackupCreationWorkflow workflow,
        IOptions<BackupSchedulerOptions> options)
    {
        _runs = runs
            ?? throw new ArgumentNullException(nameof(runs));

        _settings = settings
            ?? throw new ArgumentNullException(nameof(settings));

        _workflow = workflow
            ?? throw new ArgumentNullException(nameof(workflow));

        _options = options?.Value
            ?? throw new ArgumentNullException(nameof(options));
    }

    internal async Task<BackupOperationResponse> ExecuteAsync(
        Guid scheduledRunId,
        CancellationToken cancellationToken = default)
    {
        if (scheduledRunId == Guid.Empty)
        {
            throw new ArgumentException(
                "Scheduled run ID is required.",
                nameof(scheduledRunId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled)
        {
            throw new InvalidOperationException(
                "Automatic backup scheduling is disabled.");
        }

        var settings = await _settings.GetAsync(
            cancellationToken);

        if (settings is null ||
            !settings.IsAutomaticBackupEnabled)
        {
            throw new InvalidOperationException(
                "Automatic backup scheduling is disabled in settings.");
        }

        var intendedBackupId =
            await _runs.TryClaimWithReservationAsync(
                scheduledRunId,
                DateTime.UtcNow,
                cancellationToken);

        if (!intendedBackupId.HasValue)
        {
            throw new InvalidOperationException(
                "Scheduled run could not be claimed.");
        }

        var result = await _workflow.CreateScheduledAsync(
            new CreateBackupRequest
            {
                IsProtected = true
            },
            intendedBackupId.Value,
            cancellationToken);

        if (result.Status != BackupStatus.Completed ||
            result.BackupHistoryId != intendedBackupId.Value ||
            result.FailureCode is not null)
        {
            throw new InvalidOperationException(
                "Scheduled backup finalization was not confirmed.");
        }

        var completed = await _runs.TryCompleteAsync(
            scheduledRunId,
            intendedBackupId.Value,
            DateTime.UtcNow,
            CancellationToken.None);

        if (!completed)
        {
            throw new InvalidOperationException(
                "Backup completed, but scheduled-run completion " +
                "could not be recorded. Recovery review required.");
        }

        return result;
    }
}
