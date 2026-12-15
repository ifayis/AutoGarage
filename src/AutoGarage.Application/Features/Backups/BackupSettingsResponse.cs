using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupSettingsResponse
{
    public Guid BackupSettingsId { get; set; }
    public bool IsAutomaticBackupEnabled { get; set; }
    public TimeOnly ScheduledTime { get; set; }
    public string TimeZone { get; set; } = string.Empty;
    public bool RunMissedBackupOnStartup { get; set; }
    public int DailyRetentionDays { get; set; }
    public int MonthlyRetentionMonths { get; set; }
    public bool IsExternalBackupEnabled { get; set; }
    public string? ExternalBackupPath { get; set; }
    public bool IsEncryptionRequired { get; set; }
    public bool VerifyAfterBackup { get; set; }
    public bool CreatePreRestoreBackup { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
