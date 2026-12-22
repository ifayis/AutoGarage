using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Backups;

/// <summary>Scheduling preferences. The global BackupScheduler.Enabled gate remains independent.</summary>
public sealed class UpdateBackupSchedulingRequest : IValidatableObject
{
    public bool? IsAutomaticBackupEnabled { get; set; }
    public TimeOnly? ScheduledTime { get; set; }
    public bool? RunMissedBackupOnStartup { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsAutomaticBackupEnabled.HasValue)
            yield return new ValidationResult("Automatic backup preference is required.", new[] { nameof(IsAutomaticBackupEnabled) });

        if (!ScheduledTime.HasValue)
            yield return new ValidationResult("Scheduled Oman time is required.", new[] { nameof(ScheduledTime) });

        if (!RunMissedBackupOnStartup.HasValue)
            yield return new ValidationResult("Missed-run preference is required.", new[] { nameof(RunMissedBackupOnStartup) });

        if (ScheduledTime.HasValue &&
            ScheduledTime.Value.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            yield return new ValidationResult(
                "Scheduled time must use whole seconds.",
                new[] { nameof(ScheduledTime) });
        }
    }
}
