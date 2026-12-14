namespace AutoGarage.Domain.Entities;

public sealed class BackupSettings
{
    public static readonly Guid DefaultId =
        Guid.Parse("8f3d9a71-6b24-4c85-9e12-7a50d6f2b301");

    public Guid BackupSettingsId { get; set; } = DefaultId;


    // Automatic backup

    public bool IsAutomaticBackupEnabled { get; set; } = true;

    public TimeOnly ScheduledTime { get; set; } =
        new TimeOnly(21, 0);

    public string TimeZone { get; set; } = "Asia/Muscat";

    public bool RunMissedBackupOnStartup { get; set; } = true;


    // Retention

    public int DailyRetentionDays { get; set; } = 30;

    public int MonthlyRetentionMonths { get; set; } = 12;


    // External backup

    public bool IsExternalBackupEnabled { get; set; }

    public string? ExternalBackupPath { get; set; }


    // Mandatory protection

    public bool IsEncryptionRequired { get; set; } = true;

    public bool VerifyAfterBackup { get; set; } = true;

    public bool CreatePreRestoreBackup { get; set; } = true;


    // Audit information

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public long? CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }
}