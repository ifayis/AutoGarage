
namespace AutoGarage.Infrastructure.Backups.Scheduling;

public sealed class BackupSchedulerOptions
{
    public const string SectionName = "BackupScheduler";

    public bool Enabled { get; set; } = false;

    public bool AllowMissedBackupOnStartup { get; set; } = false;

    public int CheckIntervalSeconds { get; set; } = 60;
}