
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed class BackupSchedulerHostedService
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<BackupSchedulerOptions> _options;
    private readonly ILogger<BackupSchedulerHostedService> _logger;
    private readonly IBackupMaintenanceState _maintenance;

    public BackupSchedulerHostedService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<BackupSchedulerOptions> options,
        ILogger<BackupSchedulerHostedService> logger,
        IBackupMaintenanceState maintenance)
    {
        _scopeFactory = scopeFactory
            ?? throw new ArgumentNullException(nameof(scopeFactory));

        _options = options
            ?? throw new ArgumentNullException(nameof(options));

        _logger = logger
            ?? throw new ArgumentNullException(nameof(logger));

        _maintenance = maintenance
            ?? throw new ArgumentNullException(nameof(maintenance));
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var applicationStartedAtUtc = DateTimeOffset.UtcNow;

        _logger.LogInformation(
            "AutoGarage backup scheduler service started. Enabled: {Enabled}",
            _options.CurrentValue.Enabled);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckScheduleAsync(
                    applicationStartedAtUtc,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Automatic backup scheduler check failed.");
            }

            try
            {
                var interval = Math.Clamp(
                    _options.CurrentValue.CheckIntervalSeconds,
                    30,
                    3600);

                await Task.Delay(
                    TimeSpan.FromSeconds(interval),
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation(
            "AutoGarage backup scheduler service stopped.");
    }

    private async Task CheckScheduleAsync(
        DateTimeOffset applicationStartedAtUtc,
        CancellationToken cancellationToken)
    {
        if (!_maintenance.TryEnterRequest())
        {
            _logger.LogDebug(
                "Backup scheduling skipped during maintenance.");
            return;
        }

        try
        {
            await CheckScheduleCoreAsync(
                applicationStartedAtUtc,
                cancellationToken);
        }
        finally
        {
            _maintenance.ExitRequest();
        }
    }

    private async Task CheckScheduleCoreAsync(
        DateTimeOffset applicationStartedAtUtc,
        CancellationToken cancellationToken)
    {
        var options = _options.CurrentValue;

        if (!options.Enabled)
            return;

        await using var scope =
            _scopeFactory.CreateAsyncScope();

        var settingsRepository =
            scope.ServiceProvider.GetRequiredService<
                IBackupSettingsRepository>();

        var runRepository =
            scope.ServiceProvider.GetRequiredService<
                IBackupScheduledRunRepository>();

        var coordinator =
            scope.ServiceProvider.GetRequiredService<
                BackupScheduledExecutionCoordinator>();

        var settings = await settingsRepository.GetAsync(
            cancellationToken);

        if (settings is null ||
            !settings.IsAutomaticBackupEnabled)
        {
            return;
        }

        if (!string.Equals(
            settings.TimeZone,
            "Asia/Muscat",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Unexpected automatic backup timezone.");
        }

        var nowUtc = DateTimeOffset.UtcNow;

        var omanZone = TimeZoneInfo.FindSystemTimeZoneById(
            OperatingSystem.IsWindows()
                ? "Arabian Standard Time"
                : "Asia/Muscat");

        var omanNow = TimeZoneInfo.ConvertTime(
            nowUtc,
            omanZone);

        var omanDate = DateOnly.FromDateTime(
            omanNow.DateTime);

        var scheduledAtUtc =
            BackupScheduleCalculator.GetOccurrenceForDate(
                omanDate,
                settings.ScheduledTime,
                settings.TimeZone);

        var allowMissed =
            options.AllowMissedBackupOnStartup &&
            settings.RunMissedBackupOnStartup;

        if (!ShouldExecuteOccurrence(
            scheduledAtUtc,
            nowUtc,
            applicationStartedAtUtc,
            allowMissed))
        {
            return;
        }

        if (scheduledAtUtc <= applicationStartedAtUtc &&
            !allowMissed)
        {
            return;
        }

        var unresolved =
            await runRepository.GetUnresolvedAsync(
                cancellationToken);

        if (unresolved.Any(x => x.Status == "Running"))
        {
            _logger.LogDebug(
                "Automatic backup blocked by unresolved Running record.");
            return;
        }

        var occurrence = scheduledAtUtc.UtcDateTime;

        var run =
            await runRepository.GetByScheduledTimeAsync(
                occurrence,
                cancellationToken);

        if (run is null)
        {
            try
            {
                run = await runRepository.CreatePendingAsync(
                    occurrence,
                    cancellationToken);
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException sqlException &&
                      sqlException.Number is 2601 or 2627)
            {
                _logger.LogInformation(
                    "Scheduled occurrence {OccurrenceUtc} already exists. " +
                    "It will be checked on the next polling cycle.",
                    occurrence);
                
                return;
            }
        }

        if (run.Status != "Pending")
            return;

        cancellationToken.ThrowIfCancellationRequested();

        _logger.LogInformation(
            "Executing scheduled backup for occurrence {OccurrenceUtc}",
            occurrence);

        var savedBackup = await coordinator.ExecuteAsync(
            run.BackupScheduledRunId,
            cancellationToken);

        _logger.LogInformation(
            "Scheduled backup completed for occurrence {OccurrenceUtc}",
            occurrence);

        if (options.RetentionMode == "Off") return;
        try
        {
            await using var fresh = _scopeFactory.CreateAsyncScope();
            await fresh.ServiceProvider.GetRequiredService<Retention.ScheduledRetention>()
                .RunAsync(run.BackupScheduledRunId, savedBackup.BackupHistoryId,
                    options, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Backup {BackupId} completed. Retention stopped. Check journals and quarantine before retrying.", savedBackup.BackupHistoryId);
        }
    }

    internal static bool ShouldExecuteOccurrence(
        DateTimeOffset scheduledAtUtc,
        DateTimeOffset nowUtc,
        DateTimeOffset applicationStartedAtUtc,
        bool allowMissed)
    {
        if (scheduledAtUtc > nowUtc)
            return false;

        if (scheduledAtUtc <= applicationStartedAtUtc &&
            !allowMissed)
            return false;

        return true;
    }

}
