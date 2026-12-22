
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/backup-settings")]
[Authorize(Roles = "Admin")]
public sealed class BackupSettingsController : ControllerBase
{
    private readonly IBackupSettingsService _service;

    public BackupSettingsController(
        IBackupSettingsService service)
    {
        _service = service
            ?? throw new ArgumentNullException(nameof(service));
    }

    [HttpGet("scheduling")]
    public async Task<ActionResult<BackupSettingsResponse>> GetScheduling(
        CancellationToken cancellationToken)
    {
        var settings = await _service.GetAsync(cancellationToken);

        if (settings is null)
        {
            return NotFound(new
            {
                Message = "Backup settings have not been initialized."
            });
        }

        return Ok(new BackupSettingsResponse
        {
            BackupSettingsId = settings.BackupSettingsId,
            IsAutomaticBackupEnabled = settings.IsAutomaticBackupEnabled,
            ScheduledTime = settings.ScheduledTime,
            TimeZone = settings.TimeZone,
            RunMissedBackupOnStartup = settings.RunMissedBackupOnStartup,
            DailyRetentionDays = settings.DailyRetentionDays,
            MonthlyRetentionMonths = settings.MonthlyRetentionMonths,
            IsExternalBackupEnabled = settings.IsExternalBackupEnabled,
            ExternalBackupPath = settings.ExternalBackupPath,
            IsEncryptionRequired = settings.IsEncryptionRequired,
            VerifyAfterBackup = settings.VerifyAfterBackup,
            CreatePreRestoreBackup = settings.CreatePreRestoreBackup,
            UpdatedAt = settings.UpdatedAt
        });
    }

    [HttpPut("scheduling")]
    public async Task<ActionResult<BackupSettingsResponse>> UpdateScheduling(
        [FromBody] UpdateBackupSchedulingRequest request,
        CancellationToken cancellationToken)
    {
        var settings = await _service.UpdateSchedulingAsync(
            request, cancellationToken);

        return Ok(new BackupSettingsResponse
        {
            BackupSettingsId = settings.BackupSettingsId,
            IsAutomaticBackupEnabled = settings.IsAutomaticBackupEnabled,
            ScheduledTime = settings.ScheduledTime,
            TimeZone = settings.TimeZone,
            RunMissedBackupOnStartup = settings.RunMissedBackupOnStartup,
            DailyRetentionDays = settings.DailyRetentionDays,
            MonthlyRetentionMonths = settings.MonthlyRetentionMonths,
            IsExternalBackupEnabled = settings.IsExternalBackupEnabled,
            ExternalBackupPath = settings.ExternalBackupPath,
            IsEncryptionRequired = settings.IsEncryptionRequired,
            VerifyAfterBackup = settings.VerifyAfterBackup,
            CreatePreRestoreBackup = settings.CreatePreRestoreBackup,
            UpdatedAt = settings.UpdatedAt
        });
    }

    [HttpGet("retention")]
    public async Task<ActionResult<BackupRetentionResponse>>
        GetRetention(CancellationToken cancellationToken)
    {
        var settings = await _service.GetAsync(
            cancellationToken);

        if (settings is null)
        {
            return NotFound(new
            {
                Message = "Backup settings have not been initialized."
            });
        }

        return Ok(new BackupRetentionResponse
        {
            DailyRetentionDays = settings.DailyRetentionDays,
            MonthlyRetentionMonths = settings.MonthlyRetentionMonths,
            UpdatedAt = settings.UpdatedAt
        });
    }

    [HttpPut("retention")]
    public async Task<ActionResult<BackupRetentionResponse>>
        UpdateRetention(
            [FromBody] UpdateBackupRetentionRequest request,
            CancellationToken cancellationToken)
    {
        var settings = await _service.UpdateRetentionAsync(
            request,
            cancellationToken);

        return Ok(new BackupRetentionResponse
        {
            DailyRetentionDays = settings.DailyRetentionDays,
            MonthlyRetentionMonths = settings.MonthlyRetentionMonths,
            UpdatedAt = settings.UpdatedAt
        });
    }
}
