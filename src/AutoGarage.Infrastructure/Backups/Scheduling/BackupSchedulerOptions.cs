
namespace AutoGarage.Infrastructure.Backups.Scheduling;

public sealed class BackupSchedulerOptions
{
    public const string SectionName = "BackupScheduler";

    // Off, Preview or Apply. Opt-in only, scoped to an exact database.
    public string RetentionMode { get; set; } = "Off";
    public string RetentionDatabase { get; set; } = "";

    public bool Enabled { get; set; } = false;

    public bool AllowMissedBackupOnStartup { get; set; } = false;

    public int CheckIntervalSeconds { get; set; } = 60;
}