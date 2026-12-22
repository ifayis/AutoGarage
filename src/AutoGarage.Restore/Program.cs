
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Restore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;


if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine(
        "AutoGarage offline recovery requires Windows.");
    return 1;
}

var isPreflight =
    args.Length == 4 &&
    args[0] == "--preflight" &&
    Guid.TryParse(args[1], out _) &&
    args[2] == "--config" &&
    Path.IsPathFullyQualified(args[3]);

var isOtherCommand =
    args.Length == 3 &&
    args[0] is ("--check-offline" or "--status" or "--check-services") &&
    args[1] == "--config" &&
    Path.IsPathFullyQualified(args[2]);

var isRecoveryEvidence =
    args.Length == 3 &&
    args[0] == "--recovery-evidence" &&
    args[1] == "--config" &&
    Path.IsPathFullyQualified(args[2]);


Guid testBackupId = Guid.Empty;

var isTestRestore =
    args.Length == 6 &&
    args[0] == "--restore-test" &&
    Guid.TryParse(args[1], out testBackupId) &&
    testBackupId != Guid.Empty &&
    args[2] == "--config" &&
    Path.IsPathFullyQualified(args[3]) &&
    args[4] == "--confirm" &&
    args[5] == "AutoGarage_BackupTests";

if (!isPreflight &&
    !isOtherCommand &&
    !isRecoveryEvidence &&
    !isTestRestore)
{
    Console.WriteLine("Usage:");
    Console.WriteLine(
        "  AutoGarage.Restore --check-offline --config <API-appsettings.json>");
    Console.WriteLine(
        "  AutoGarage.Restore --status --config <API-appsettings.json>");
    Console.WriteLine(
        "  AutoGarage.Restore --preflight <BackupHistoryId> --config <API-appsettings.json>");
    Console.WriteLine(
        "  AutoGarage.Restore --check-services --config <API-appsettings.json>");
    Console.WriteLine(
        "  AutoGarage.Restore --recovery-evidence --config <API-appsettings.json>");
    Console.WriteLine(
        "  AutoGarage.Restore --restore-test <BackupId> --config <API-appsettings.json> --confirm AutoGarage_BackupTests");
    return 1;
}

try
{
    var configPath = Path.GetFullPath(
        isPreflight || isTestRestore
            ? args[3]
            : args[2]);

    if (!File.Exists(configPath) ||
        !string.Equals(
            Path.GetFileName(configPath),
            "appsettings.json",
            StringComparison.OrdinalIgnoreCase))
    {
        throw new FileNotFoundException(
            "Select the installed AutoGarage API appsettings.json.",
            configPath);
    }

    var configDirectory = Path.GetDirectoryName(configPath)
        ?? throw new InvalidOperationException(
            "Invalid configuration directory.");

    var current = new DirectoryInfo(configDirectory);

    while (current != null)
    {
        if (current.Exists &&
            current.Attributes.HasFlag(
                FileAttributes.ReparsePoint))
        {
            throw new IOException(
                "Configuration directory contains a reparse point.");
        }

        current = current.Parent;
    }

    if (File.GetAttributes(configPath)
        .HasFlag(FileAttributes.ReparsePoint))
    {
        throw new IOException(
            "Configuration file cannot be a symbolic link.");
    }

    var environment =
        Environment.GetEnvironmentVariable(
            "ASPNETCORE_ENVIRONMENT")
        ?? Environment.GetEnvironmentVariable(
            "DOTNET_ENVIRONMENT")
        ?? "Production";

    var configuration = new ConfigurationBuilder()
        .SetBasePath(configDirectory)
        .AddJsonFile("appsettings.json", optional: false)
        .AddJsonFile(
            $"appsettings.{environment}.json",
            optional: true)
        .AddEnvironmentVariables()
        .Build();

    var options = configuration
        .GetSection(BackupStorageOptions.SectionName)
        .Get<BackupStorageOptions>()
        ?? new BackupStorageOptions();

    if (string.IsNullOrWhiteSpace(options.RootDirectory) ||
        !Path.IsPathFullyQualified(options.RootDirectory))
    {
        throw new InvalidOperationException(
            "BackupStorage:RootDirectory must be an absolute path.");
    }

    options.RootDirectory =
        Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(options.RootDirectory));

    if (!Directory.Exists(options.RootDirectory))
    {
        throw new DirectoryNotFoundException(
            "Configured backup storage root does not exist.");
    }

    Console.WriteLine(
        $"Configuration: {configPath}");

    Console.WriteLine(
        $"Environment: {environment}");

    Console.WriteLine(
        $"Backup storage: {options.RootDirectory}");

    if (args[0] == "--status")
    {
        var journal = new OfflineRestoreJournal(options);
        var record = journal.Inspect();

        if (record is null)
        {
            Console.WriteLine(
                "No offline restore journal exists.");
            return 0;
        }

        Console.WriteLine(
            $"Operation: {record.OperationId}");

        Console.WriteLine(
            $"Backup: {record.BackupHistoryId}");

        Console.WriteLine(
            $"Target database: {record.TargetDatabase}");

        Console.WriteLine(
            $"State: {record.State}");

        Console.WriteLine(
            $"Recovery backup: {record.RecoveryBackupId}");

        Console.WriteLine(
            $"Updated UTC: {record.UpdatedAtUtc:O}");

        if (record.State != "Completed")
        {
            Console.Error.WriteLine(
                "An unfinished restore requires recovery review.");
            return 4;
        }

        return 0;
    }

    using var runtimeLock =
        AutoGarageRuntimeLock.Acquire(options);

    if (isRecoveryEvidence)
    {
        await OfflineRecoveryEvidence.VerifyAsync(options);
        return 0;
    }

    if (isTestRestore)
    {
        using var provider = OfflineRestoreServices.Create(
            configuration,
            options);

        using var scope = provider.CreateScope();

        var sqlFactory = scope.ServiceProvider
            .GetRequiredService<SqlBackupConnectionFactory>();

        if (!string.Equals(
            sqlFactory.DatabaseName,
            "AutoGarage_BackupTests",
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Test restoration is restricted to " +
                "AutoGarage_BackupTests. Production restore denied.");
        }

        var journal = scope.ServiceProvider
            .GetRequiredService<OfflineRestoreJournal>();

        if (journal.Inspect() is not null)
        {
            throw new InvalidOperationException(
                "An existing restore operation requires review.");
        }

        var coordinator = scope.ServiceProvider
            .GetRequiredService<
                BackupOfflineRestorePreparationService>();

        Console.WriteLine(
            "Isolated test database confirmed.");

        Console.WriteLine(
            "A protected recovery backup will be created " +
            "before replacing the test database.");

        var previousMode = Environment.GetEnvironmentVariable(
            "AUTOGARAGE_OFFLINE_RESTORE_MODE");

        try
        {
            Environment.SetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE",
                "1");

            await coordinator.ExecuteOfflineAsync(
                testBackupId,
                new RestoreBackupRequest
                {
                    ConfirmRestore = true,
                    RecoveryPassphrase = null
                });

            Console.WriteLine(
                "Test restore coordinator returned successfully.");

            Console.WriteLine(
                "Database recovery verification is still required.");

            return 0;
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE",
                previousMode);
        }
    }

    Console.WriteLine(
        "Exclusive AutoGarage runtime ownership acquired.");

    var restoreJournal = new OfflineRestoreJournal(options);
    var existing = restoreJournal.Inspect();

    if (existing is not null)
    {
        Console.Error.WriteLine(
            $"Previous restore record: {existing.State}");

        Console.Error.WriteLine(
            "Review the existing journal before proceeding.");
        return 4;
    }


    if (args[0] == "--check-services")
    {
        using var provider = OfflineRestoreServices.Create(
            configuration,
            options);

        using var scope = provider.CreateScope();

        var sqlFactory = scope.ServiceProvider
            .GetRequiredService<SqlBackupConnectionFactory>();

        _ = scope.ServiceProvider
            .GetRequiredService<BackupOfflineRestorePreparationService>();

        _ = scope.ServiceProvider
            .GetRequiredService<IBackupCreationWorkflow>();

        Console.WriteLine(
            $"Configured SQL database: {sqlFactory.DatabaseName}");

        Console.WriteLine(
            "Offline restore service dependencies resolved.");

        Console.WriteLine(
            "No SQL restore or backup operation was executed.");

        return 0;
    }

    if (isPreflight)
    {
        if (!Guid.TryParse(args[1], out var backupId) ||
            backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid backup history ID.");
        }

        await OfflineBackupPreflight.VerifyAsync(
            configuration,
            options,
            backupId);

        Console.WriteLine(
            "Encrypted backup preflight verification passed.");

        Console.WriteLine(
            "No database restoration was executed.");

        return 0;
    }

    Console.WriteLine(
        "No existing restore operation recorded.");

    Console.WriteLine(
        "Offline application ownership check passed.");

    Console.WriteLine(
        "SQL restoration remains disabled.");

    return 0;
}
catch (UnauthorizedAccessException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 3;
}
catch (IOException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}
catch (Exception ex) when (
    ex is InvalidOperationException or
          InvalidDataException or
          ArgumentException)
{
    Console.Error.WriteLine(ex.Message);
    return 4;
}
