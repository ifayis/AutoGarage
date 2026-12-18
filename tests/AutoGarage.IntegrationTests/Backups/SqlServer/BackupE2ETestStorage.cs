
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

internal sealed class BackupE2ETestStorage
{
    public BackupStorageOptions Options { get; }

    public SqlBackupPathValidator Paths { get; }

    public BackupRecoveryKeyService Keys { get; }

    public SqlBackupRecoveryJournal Journal { get; }

    public SqlBackupRecoveryGate Gate { get; }

    public BackupE2ETestStorage()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Backup E2E tests require Windows.");
        }

        var root = Path.Combine(
            @"C:\AutoGarage-BackupE2E-Test",
            Guid.NewGuid().ToString("N"));

        Options = new BackupStorageOptions
        {
            RootDirectory = root
        };

        Directory.CreateDirectory(
            Options.SqlStagingDirectory);

        Directory.CreateDirectory(
            Options.PackageDirectory);

        Directory.CreateDirectory(
            Options.KeyDirectory);

        var recoveryDirectory = Path.Combine(
            Options.CatalogDirectory,
            "Recovery");

        Directory.CreateDirectory(recoveryDirectory);

        Paths = new SqlBackupPathValidator(Options);

        Keys = new BackupRecoveryKeyService(
            Options,
            new BackupKeyProtectionService());

        var recovery =
            SqlBackupProductionRecovery.CreateForDirectories(
                recoveryDirectory,
                Options.SqlStagingDirectory);

        Journal = recovery.Journal;
        Gate = recovery.Gate;
    }
}
