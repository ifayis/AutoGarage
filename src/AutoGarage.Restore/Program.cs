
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
    args[0] is (
        "--check-offline" or
        "--status" or
        "--check-services" or
        "--review-interrupted") &&
    args[1] == "--config" &&
    Path.IsPathFullyQualified(args[2]);

var isRecoveryEvidence =
    args.Length == 3 &&
    args[0] == "--recovery-evidence" &&
    args[1] == "--config" &&
    Path.IsPathFullyQualified(args[2]);

Guid completionOperationId = Guid.Empty;

var isCompleteVerifiedTest =
    args.Length == 6 &&
    args[0] == "--complete-verified-test" &&
    Guid.TryParse(args[1], out completionOperationId) &&
    completionOperationId != Guid.Empty &&
    args[2] == "--config" &&
    Path.IsPathFullyQualified(args[3]) &&
    args[4] == "--confirm" &&
    args[5] == "AutoGarage_RestoreTests";

Guid inspectionOperationId = Guid.Empty;

var isInspectRestoreCatalogTest =
    args.Length == 6 &&
    args[0] == "--inspect-restore-catalog-test" &&
    Guid.TryParse(args[1], out inspectionOperationId) &&
    inspectionOperationId != Guid.Empty &&
    args[2] == "--config" &&
    Path.IsPathFullyQualified(args[3]) &&
    args[4] == "--confirm" &&
    args[5] == "AutoGarage_RestoreTests";

Guid archiveOperationId = Guid.Empty;

var isArchiveCompletedTest =
    args.Length == 6 &&
    args[0] == "--archive-completed-test" &&
    Guid.TryParse(args[1], out archiveOperationId) &&
    archiveOperationId != Guid.Empty &&
    args[2] == "--config" &&
    Path.IsPathFullyQualified(args[3]) &&
    args[4] == "--confirm" &&
    args[5] == "AutoGarage_RestoreTests";

Guid testBackupId = Guid.Empty;

var isTestRestore =
    args.Length == 7 &&
    args[0] == "--restore-test" &&
    Guid.TryParse(args[1], out testBackupId) &&
    testBackupId != Guid.Empty &&
    args[2] == "--config" &&
    Path.IsPathFullyQualified(args[3]) &&
    args[4] == "--confirm" &&
    (args[5] == "AutoGarage_BackupTests" ||
     args[5] == "AutoGarage_RestoreTests") &&
    args[6] == "--authorization-prompt";

if (!isPreflight &&
    !isOtherCommand &&
    !isRecoveryEvidence &&
    !isInspectRestoreCatalogTest &&
    !isArchiveCompletedTest &&
    !isCompleteVerifiedTest &&
    !isTestRestore)
{
    Console.WriteLine("Usage:");
    Console.WriteLine(
    "  AutoGarage.Restore --inspect-restore-catalog-test " +
    "<OperationId> --config <API-appsettings.json> " +
    "--confirm AutoGarage_RestoreTests");
    Console.WriteLine(
    "  AutoGarage.Restore --complete-verified-test " +
    "<OperationId> --config <API-appsettings.json> " +
    "--confirm AutoGarage_RestoreTests");
    Console.WriteLine(
    "  AutoGarage.Restore --archive-completed-test " +
    "<OperationId> --config <API-appsettings.json> " +
    "--confirm AutoGarage_RestoreTests");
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
    Console.WriteLine(
        "  AutoGarage.Restore --restore-test <BackupId> --config <API-appsettings.json> --confirm AutoGarage_RestoreTests");
    Console.WriteLine(
    "  AutoGarage.Restore --review-interrupted " +
    "--config <API-appsettings.json>");
    Console.WriteLine(
    "  AutoGarage.Restore --restore-test <BackupId> " +
    "--config <API-appsettings.json> " +
    "--confirm AutoGarage_BackupTests " +
    "--authorization-prompt");

    Console.WriteLine(
        "  AutoGarage.Restore --restore-test <BackupId> " +
        "--config <API-appsettings.json> " +
        "--confirm AutoGarage_RestoreTests " +
        "--authorization-prompt");
    return 1;
}

try
{
    var configPath = Path.GetFullPath(
        isPreflight ||
        isTestRestore ||
        isInspectRestoreCatalogTest ||
        isArchiveCompletedTest ||
        isCompleteVerifiedTest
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

    var startupSqlOptions = configuration
    .GetSection(SqlServerBackupOptions.SectionName)
    .Get<SqlServerBackupOptions>()
    ?? new SqlServerBackupOptions();

    var startupConnectionFactory =
        new SqlBackupConnectionFactory(
            configuration,
            startupSqlOptions);

    RestoreConfigurationGuard.Validate(
        options,
        startupConnectionFactory,
        environment);

    if (!string.Equals(
            environment,
            "Development",
            StringComparison.OrdinalIgnoreCase) &&
            (isTestRestore ||
             isArchiveCompletedTest ||
             isCompleteVerifiedTest))
    {
        throw new InvalidOperationException(
            "Test restore, archival and recovery resolution " +
            "commands are available only in Development.");
    }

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

        if (!string.IsNullOrWhiteSpace(record.LastCheckpoint))
        {
            Console.WriteLine(
                $"Last checkpoint: {record.LastCheckpoint}");
        }

        if (record.CheckpointAtUtc.HasValue)
        {
            Console.WriteLine(
                $"Checkpoint UTC: {record.CheckpointAtUtc.Value:O}");
        }

        if (record.PreviousRestoreHistoryId.HasValue)
        {
            Console.WriteLine(
                $"Previous restore history ID: " +
                $"{record.PreviousRestoreHistoryId.Value}");
        }

        if (record.State != "Completed")
        {
            var recoveryGuidance = record.LastCheckpoint switch
            {
                "RestoreCommandPending" =>
                    "SQL restore outcome is uncertain. " +
                    "Inspect SQL Server before any retry.",

                "RestoreCommandReturned" =>
                    "SQL restore returned successfully. " +
                    "Post-restore verification requires review.",

                "DatabaseVerified" =>
                    "Database verification passed. " +
                    "Inspect plaintext staging and cleanup.",

                "StagingCleaned" =>
                    "Staging cleanup passed. " +
                    "Catalog reconciliation has not been confirmed. " +
                    "Do not complete or retry database restoration.",

                "CatalogReconciled" =>
                    "Catalog reconciliation was recorded. " +
                    "Controlled completion requires independent " +
                    "verification of the database, packages and catalog.",

                _ =>
                    "Restore preparation or execution was interrupted. " +
                    "Inspect recovery evidence and database state."
            };

            Console.WriteLine(
                $"Recovery guidance: {recoveryGuidance}");
        }

        if (!string.IsNullOrWhiteSpace(record.FailureStage))
        {
            Console.WriteLine(
                $"Failure stage: {record.FailureStage}");
        }

        if (record.FailedAtUtc.HasValue)
        {
            Console.WriteLine(
                $"Failed UTC: {record.FailedAtUtc.Value:O}");
        }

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

    if (isInspectRestoreCatalogTest)
    {
        if (environment != "Development" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") == "1" ||
            startupConnectionFactory.DatabaseName !=
                "AutoGarage_RestoreTests" ||
            !string.Equals(
                options.RootDirectory,
                @"C:\AutoGarage-RestoreTestStorage",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Catalog inspection requires the approved " +
                "isolated restore environment.");
        }
    }

    using var runtimeLock =
        AutoGarageRuntimeLock.Acquire(options);

    if (isInspectRestoreCatalogTest)
    {
        using var inspectionProvider =
            OfflineRestoreServices.Create(
                configuration,
                options);

        using var inspectionScope =
            inspectionProvider.CreateScope();

        var evidence = await PostRestoreEvidenceInspector
            .InspectTestAsync(
                inspectionScope.ServiceProvider,
                inspectionOperationId,
                environment,
                CancellationToken.None);

        Console.WriteLine();
        Console.WriteLine(
            "===== POST-RESTORE CATALOG ASSESSMENT =====");

        Console.WriteLine(
            $"Operation ID: {evidence.OperationId}");

        Console.WriteLine(
            $"Selected backup ID: {evidence.SelectedBackupId}");

        Console.WriteLine(
            $"Recovery backup ID: {evidence.RecoveryBackupId}");

        Console.WriteLine(
            $"Selected finding: {evidence.SelectedFinding}");

        Console.WriteLine(
            $"Recovery finding: {evidence.RecoveryFinding}");

        Console.WriteLine(
            $"Selected package bytes: " +
            $"{evidence.SelectedPackageBytes}");

        Console.WriteLine(
            $"Recovery package bytes: " +
            $"{evidence.RecoveryPackageBytes}");

        Console.WriteLine(
            $"Selected package authenticated: " +
            $"{evidence.SelectedPackageAuthenticated}");

        Console.WriteLine(
            $"Selected catalog checksum matched: " +
            $"{evidence.SelectedCatalogChecksumMatched}");

        Console.WriteLine(
            $"Recovery package authenticated: " +
            $"{evidence.RecoveryPackageAuthenticated}");

        Console.WriteLine(
            $"Recovery archive checksum matched: " +
            $"{evidence.RecoveryArchiveChecksumMatched}");

        Console.WriteLine(
            $"Requires review: {evidence.RequiresReview}");

        Console.WriteLine();

        Console.WriteLine(
            "Read-only catalog inspection completed.");

        Console.WriteLine(
            "No catalog repair or database restoration was executed.");

        if (evidence.RequiresReview)
        {
            Console.WriteLine(
                "Catalog reconciliation requires further review.");

            return 12;
        }

        return 0;
    }

    if (args[0] == "--review-interrupted")
    {
        return await OfflineInterruptedRestoreAssessment
            .ExecuteAsync(
                options,
                startupConnectionFactory,
                CancellationToken.None);
    }

    if (isCompleteVerifiedTest)
    {
        await OfflineInterruptedRestoreAssessment
            .CompleteVerifiedTestAsync(
                configuration,
                options,
                startupConnectionFactory,
                completionOperationId,
                environment,
                CancellationToken.None);

        return 0;
    }

    if (isArchiveCompletedTest)
    {
        const string expectedDatabase =
            "AutoGarage_RestoreTests";

        var expectedRoot = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(
                @"C:\AutoGarage-RestoreTestStorage"));

        if (environment != "Development" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1" ||
            !string.Equals(
                options.RootDirectory,
                expectedRoot,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Completed test restore archival requires " +
                "the approved isolated environment.");
        }

        using var provider = OfflineRestoreServices.Create(
            configuration,
            options);

        using var scope = provider.CreateScope();

        var sqlFactory = scope.ServiceProvider
            .GetRequiredService<SqlBackupConnectionFactory>();

        if (!string.Equals(
                sqlFactory.DatabaseName,
                expectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Unexpected database configured for archival.");
        }

        var journal = scope.ServiceProvider
            .GetRequiredService<OfflineRestoreJournal>();

        var record = journal.Inspect()
            ?? throw new InvalidOperationException(
                "No completed restore journal exists.");

        if (record.OperationId != archiveOperationId ||
            record.State != "Completed" ||
            !string.Equals(
                record.TargetDatabase,
                expectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Restore operation is not eligible for archival.");
        }

        var stagingDirectory = Path.Combine(
            expectedRoot,
            "Temp",
            "SqlStaging");

        var directory = new DirectoryInfo(stagingDirectory);

        while (directory is not null)
        {
            if (!directory.Exists ||
                (directory.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Unsafe or missing restore staging directory.");
            }

            directory = directory.Parent;
        }

        if (Directory.EnumerateFileSystemEntries(
                stagingDirectory).Any())
        {
            throw new InvalidOperationException(
                "Restore staging must be empty before archival.");
        }

        journal.ArchiveCompleted(
            archiveOperationId,
            expectedDatabase);

        var archivePath = Path.Combine(
            options.CatalogDirectory,
            "RestoreArchive",
            $"{archiveOperationId:N}.json");

        if (!File.Exists(archivePath) ||
            journal.Inspect() is not null)
        {
            throw new InvalidOperationException(
                "Restore journal archival verification failed.");
        }

        Console.WriteLine(
            $"Archived operation: {archiveOperationId}");

        Console.WriteLine(
            $"Archive location: {archivePath}");

        Console.WriteLine(
            "Completed restore journal archived successfully.");

        Console.WriteLine(
            "No database restoration was executed.");

        return 0;
    }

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

        var expectedTarget = args[5];

        if (expectedTarget != "AutoGarage_BackupTests" &&
            expectedTarget != "AutoGarage_RestoreTests")
        {
            throw new InvalidOperationException(
                "Production database restoration is disabled.");
        }

        if (!string.Equals(
                sqlFactory.DatabaseName,
                expectedTarget,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Restore target does not match explicit confirmation. " +
                $"Configured database: {sqlFactory.DatabaseName}. " +
                $"Confirmed database: {expectedTarget}.");
        }

        var journal = scope.ServiceProvider
            .GetRequiredService<OfflineRestoreJournal>();

        if (journal.Inspect() is not null)
        {
            throw new InvalidOperationException(
                "An existing restore operation requires review.");
        }

        if (Console.IsInputRedirected)
        {
            throw new InvalidOperationException(
                "Restore authorization requires " +
                "an interactive console.");
        }

        Console.WriteLine(
            $"Selected backup: {testBackupId}");

        Console.WriteLine(
            $"Confirmed database: {expectedTarget}");

        Console.Write(
            "Enter administrator restore authorization ID: ");

        var authorizationInput = Console.ReadLine();

        if (!Guid.TryParse(
                authorizationInput,
                out var authorizationId) ||
            authorizationId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "A valid restore authorization ID is required.");
        }

        authorizationInput = null;

        var coordinator = scope.ServiceProvider
            .GetRequiredService<
                BackupOfflineRestorePreparationService>();

        Console.WriteLine(
            $"Isolated test database confirmed: {expectedTarget}");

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
                authorizationId,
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
catch (Microsoft.Data.SqlClient.SqlException ex)
    when (ex.Number == -2)
{
    Console.Error.WriteLine(
        "SQL Server connection or command timed out.");

    Console.Error.WriteLine(
        "Verify SQL Server availability and database state.");

    Console.Error.WriteLine(
        "Inspect the restore journal before retrying.");

    return 6;
}
catch (Microsoft.Data.SqlClient.SqlException ex)
    when (ex.Number == 18456)
{
    Console.Error.WriteLine(
        "SQL Server authentication failed.");

    Console.Error.WriteLine(
        "Verify the configured SQL Server access.");

    return 7;
}
catch (Microsoft.Data.SqlClient.SqlException ex)
{
    Console.Error.WriteLine(
        $"SQL Server operation failed. Error number: {ex.Number}.");

    Console.Error.WriteLine(
        "Database restoration may be incomplete. " +
        "Verify the database and restore journal " +
        "before attempting another operation.");

    return 8;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine(
        "The offline operation was cancelled.");

    Console.Error.WriteLine(
        "Inspect the restore journal before retrying.");

    return 9;
}
catch (AggregateException ex)
{
    Console.Error.WriteLine(
        "Multiple failures occurred during the " +
        "offline operation.");

    foreach (var failure in ex.Flatten().InnerExceptions)
    {
        if (failure is Microsoft.Data.SqlClient.SqlException sql)
        {
            Console.Error.WriteLine(
                $"SQL Server failure: {sql.Number}");
        }
        else
        {
            Console.Error.WriteLine(
                $"Failure category: {failure.GetType().Name}");
        }
    }

    Console.Error.WriteLine(
        "Recovery journal or database verification " +
        "is required before continuing.");

    return 10;
}
catch (System.Security.Cryptography.CryptographicException)
{
    Console.Error.WriteLine(
        "Protected authorization or backup data " +
        "could not be authenticated.");

    return 5;
}
catch (System.Text.Json.JsonException)
{
    Console.Error.WriteLine(
        "Authorization or recovery data is invalid.");

    return 5;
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
catch (Exception ex)
{
    Console.Error.WriteLine(
        $"Unexpected offline operation failure: " +
        $"{ex.GetType().Name}.");

    Console.Error.WriteLine(
        "Verify database status, recovery evidence " +
        "and restore journal before continuing.");

    return 11;
}
