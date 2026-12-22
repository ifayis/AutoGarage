
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupSettingsService : IBackupSettingsService
{
    private readonly IBackupSettingsRepository _repository;

    public BackupSettingsService(
        IBackupSettingsRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));
    }

    public Task<BackupSettings?> GetAsync(
        CancellationToken cancellationToken = default)
    {
        return _repository.GetAsync(cancellationToken);
    }

    public Task<BackupSettings> UpdateSchedulingAsync(
        UpdateBackupSchedulingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!request.IsAutomaticBackupEnabled.HasValue ||
            !request.ScheduledTime.HasValue ||
            !request.RunMissedBackupOnStartup.HasValue)
        {
            throw new ArgumentException(
                "All scheduling settings are required.",
                nameof(request));
        }

        if (request.ScheduledTime.Value.Ticks %
            TimeSpan.TicksPerSecond != 0)
        {
            throw new ArgumentException(
                "Scheduled time must use whole seconds.",
                nameof(request));
        }

        return _repository.UpdateAsync(
            settings =>
            {
                settings.IsAutomaticBackupEnabled =
                    request.IsAutomaticBackupEnabled.Value;
                settings.ScheduledTime =
                    request.ScheduledTime.Value;
                settings.RunMissedBackupOnStartup =
                    request.RunMissedBackupOnStartup.Value;
            },
            cancellationToken);
    }

    public Task<BackupSettings> UpdateRetentionAsync(
        UpdateBackupRetentionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.DailyRetentionDays <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.DailyRetentionDays));
        }

        if (request.MonthlyRetentionMonths <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.MonthlyRetentionMonths));
        }

        return _repository.UpdateAsync(
            settings =>
            {
                settings.DailyRetentionDays =
                    request.DailyRetentionDays;

                settings.MonthlyRetentionMonths =
                    request.MonthlyRetentionMonths;
            },
            cancellationToken);
    }
}
