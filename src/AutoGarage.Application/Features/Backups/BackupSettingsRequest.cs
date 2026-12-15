using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupSettingsRequest : IValidatableObject
{
    [Required] public bool? IsAutomaticBackupEnabled { get; set; }
    [Required] public TimeOnly? ScheduledTime { get; set; }
    [Required] public bool? RunMissedBackupOnStartup { get; set; }
    [Required, Range(1, 365)] public int? DailyRetentionDays { get; set; }
    [Required, Range(1, 120)] public int? MonthlyRetentionMonths { get; set; }
    [Required] public bool? IsExternalBackupEnabled { get; set; }
    [MaxLength(2048)] public string? ExternalBackupPath { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (IsExternalBackupEnabled == true && string.IsNullOrWhiteSpace(ExternalBackupPath))
            yield return new ValidationResult("External backup path is required.", [nameof(ExternalBackupPath)]);
        if (ScheduledTime.HasValue && ScheduledTime.Value.Ticks % TimeSpan.TicksPerSecond != 0)
            yield return new ValidationResult("Scheduled time must use whole seconds.", [nameof(ScheduledTime)]);
    }
}
