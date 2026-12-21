namespace AutoGarage.Infrastructure.Backups.Options;

public sealed class BackupStorageOptions
{
    public const string SectionName = "BackupStorage";

    public string RootDirectory { get; set; } =
        Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.CommonApplicationData),
            "AutoGarage",
            "BackupStorage");

    public string PackageDirectory =>
        Path.Combine(RootDirectory, "Packages");

    public string TemporaryDirectory =>
        Path.Combine(RootDirectory, "Temp");

    public string SqlStagingDirectory =>
        Path.Combine(TemporaryDirectory, "SqlStaging");

    public string KeyDirectory =>
        Path.Combine(RootDirectory, "Keys");

    public string CatalogDirectory =>
        Path.Combine(RootDirectory, "Catalog");

    public string RetentionQuarantineDirectory =>
    Path.Combine(
        RootDirectory,
        "Quarantine",
        "Retention");

    public const string PackageExtension = ".agbackup";

    public const int BufferSize = 1024 * 1024;

    public const int PackageFormatVersion = 1;
}