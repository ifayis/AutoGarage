namespace AutoGarage.Infrastructure.Backups.SqlServer;

public sealed class SqlBackupMetadata
{
    public string DatabaseName { get; init; } = string.Empty;

    public string? ServerName { get; init; }

    public int BackupType { get; init; }

    public int Position { get; init; }
    
    public Guid BackupSetGuid { get; init; }

    public DateTime BackupStartDate { get; init; }

    public DateTime BackupFinishDate { get; init; }

    public decimal BackupSizeBytes { get; init; }

    public bool HasBackupChecksums { get; init; }

    public bool IsCopyOnly { get; init; }

    public bool IsDamaged { get; init; }

    public int SoftwareVersionMajor { get; init; }

    public int SoftwareVersionMinor { get; init; }

    public int SoftwareVersionBuild { get; init; }

    public string SqlServerVersion =>
        $"{SoftwareVersionMajor}." +
        $"{SoftwareVersionMinor}." +
        $"{SoftwareVersionBuild}";
}