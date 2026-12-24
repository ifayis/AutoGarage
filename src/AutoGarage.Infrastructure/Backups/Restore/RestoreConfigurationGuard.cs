using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups.Restore;

public static class RestoreConfigurationGuard
{
    private const string ProductionDatabase =
        "AutoGarageDb";

    public static void Validate(
        BackupStorageOptions storageOptions,
        SqlBackupConnectionFactory connectionFactory,
        string environment)
    {
        ArgumentNullException.ThrowIfNull(storageOptions);
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentException.ThrowIfNullOrWhiteSpace(environment);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "AutoGarage backup and restoration " +
                "require Windows.");
        }

        if (string.IsNullOrWhiteSpace(
                storageOptions.RootDirectory) ||
            !Path.IsPathFullyQualified(
                storageOptions.RootDirectory))
        {
            throw new InvalidOperationException(
                "Backup storage must use an absolute path.");
        }

        var configuredRoot =
            Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(
                    storageOptions.RootDirectory));

        var isDevelopment = string.Equals(
            environment,
            "Development",
            StringComparison.OrdinalIgnoreCase);

        if (IsEnabled("AUTOGARAGE_OFFLINE_RESTORE_MODE"))
        {
            throw new InvalidOperationException(
                "Externally enabled offline restore mode " +
                "is not permitted.");
        }

        if (isDevelopment)
        {
            ValidateDevelopmentConfiguration(
                configuredRoot,
                connectionFactory.DatabaseName);

            return;
        }

        ValidateProductionConfiguration(
            configuredRoot,
            connectionFactory.DatabaseName);
    }

    private static void ValidateProductionConfiguration(
        string configuredRoot,
        string databaseName)
    {
        if (IsEnabled("AUTOGARAGE_ISOLATED_RESTORE_TEST") ||
            IsEnabled("AUTOGARAGE_RUN_FAILED_BACKUP_CLEANUP") ||
            IsEnabled("AUTOGARAGE_VALIDATE_BACKUP_CATALOG"))
        {
            throw new InvalidOperationException(
                "Development backup and restore overrides " +
                "are prohibited outside Development.");
        }

        if (!string.Equals(
                databaseName,
                ProductionDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Unexpected production database configuration.");
        }

        var approvedRoot =
            GetProductionRoot();

        if (!string.Equals(
                configuredRoot,
                approvedRoot,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Production backup storage does not match " +
                "the approved location.");
        }

        ValidateExistingDirectoryChain(configuredRoot);
    }

    private static void ValidateDevelopmentConfiguration(
        string configuredRoot,
        string databaseName)
    {
        const string testDatabase =
            "AutoGarage_RestoreTests";

        var testRoot = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(
                @"C:\AutoGarage-RestoreTestStorage"));

        var isolatedMode =
            IsEnabled("AUTOGARAGE_ISOLATED_RESTORE_TEST");

        var usesTestDatabase = string.Equals(
            databaseName,
            testDatabase,
            StringComparison.OrdinalIgnoreCase);

        var usesTestStorage = string.Equals(
            configuredRoot,
            testRoot,
            StringComparison.OrdinalIgnoreCase);

        if (isolatedMode)
        {
            if (!string.Equals(
                    databaseName,
                    testDatabase,
                    StringComparison.Ordinal) ||
                !usesTestStorage)
            {
                throw new InvalidOperationException(
                    "Isolated restore mode requires the approved " +
                    "test database and storage directory.");
            }
        }
        else if (usesTestDatabase || usesTestStorage)
        {
            throw new InvalidOperationException(
                "Isolated restore database and storage require " +
                "explicit isolated restore mode.");
        }

        ValidateExistingDirectoryChain(configuredRoot);
    }

    private static string GetProductionRoot()
    {
        var commonData = Environment.GetFolderPath(
            Environment.SpecialFolder.CommonApplicationData);

        if (string.IsNullOrWhiteSpace(commonData))
        {
            throw new InvalidOperationException(
                "System application data directory is unavailable.");
        }

        return Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(
                Path.Combine(
                    commonData,
                    "AutoGarage",
                    "BackupStorage")));
    }

    private static bool IsEnabled(string variableName)
    {
        return string.Equals(
            Environment.GetEnvironmentVariable(variableName),
            "1",
            StringComparison.Ordinal);
    }

    private static void ValidateExistingDirectoryChain(
        string directory)
    {
        DirectoryInfo? current =
            new DirectoryInfo(directory);

        while (current is not null)
        {
            if (current.Exists &&
                (current.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Backup storage cannot use symbolic " +
                    "links or reparse points.");
            }

            current = current.Parent;
        }
    }
}