
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed record SqlBackupRecoveryDependencies(
    SqlBackupRecoveryJournal Journal,
    SqlBackupRecoveryGate Gate);

internal static class SqlBackupProductionRecovery
{

    internal static SqlBackupRecoveryDependencies Create(
        SqlBackupPathValidator pathValidator,
        SqlBackupConnectionFactory connectionFactory)
    {
        return CreateCore(
            pathValidator,
            connectionFactory,
            isolatedRestore: false);
    }

    internal static SqlBackupRecoveryDependencies CreateForIsolatedRestore(
        SqlBackupPathValidator pathValidator,
        SqlBackupConnectionFactory connectionFactory)
    {
        return CreateCore(
            pathValidator,
            connectionFactory,
            isolatedRestore: true);
    }

    private static SqlBackupRecoveryDependencies CreateCore(
        SqlBackupPathValidator pathValidator,
        SqlBackupConnectionFactory connectionFactory,
        bool isolatedRestore)
    {
        ArgumentNullException.ThrowIfNull(pathValidator);
        ArgumentNullException.ThrowIfNull(connectionFactory);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "AutoGarage recovery requires Windows.");
        }

        var productionRoot = Path.GetFullPath(
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.CommonApplicationData),
                "AutoGarage",
                "BackupStorage"));

        var testRoot = Path.GetFullPath(
            @"C:\AutoGarage-RestoreTestStorage");

        var databaseName = connectionFactory.DatabaseName;

        var testModeEnabled = string.Equals(
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST"),
            "1",
            StringComparison.Ordinal);

        var environment =
            Environment.GetEnvironmentVariable(
                "ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable(
                "DOTNET_ENVIRONMENT")
            ?? "Production";

        var isRestoreTestDatabase = string.Equals(
            databaseName,
            "AutoGarage_RestoreTests",
            StringComparison.Ordinal);

        if (testModeEnabled && !isRestoreTestDatabase)
        {
            throw new InvalidOperationException(
                "Isolated restore test mode is restricted to " +
                "AutoGarage_RestoreTests.");
        }

        var useTestStorage =
            testModeEnabled &&
            isRestoreTestDatabase &&
            string.Equals(
                environment,
                "Development",
                StringComparison.Ordinal);

        if (testModeEnabled && !useTestStorage)
        {
            throw new InvalidOperationException(
                "Isolated restore testing requires " +
                "the Development environment.");
        }

        var approvedRoot = useTestStorage
            ? testRoot
            : productionRoot;

        var approvedStaging = Path.GetFullPath(
            Path.Combine(
                approvedRoot,
                "Temp",
                "SqlStaging"));

        var configuredBackupPath =
            pathValidator.CreateBackupPath(Guid.NewGuid());

        var configuredStaging = Path.GetDirectoryName(
            Path.GetFullPath(configuredBackupPath))
            ?? throw new InvalidOperationException(
                "Configured SQL staging path is invalid.");

        if (!string.Equals(
                Path.TrimEndingDirectorySeparator(
                    configuredStaging),
                Path.TrimEndingDirectorySeparator(
                    approvedStaging),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Configured SQL staging directory does not " +
                "match the approved recovery location.");
        }

        if (isolatedRestore && !useTestStorage)
        {
            throw new InvalidOperationException(
                "Isolated restore initialization requires " +
                "the approved Development test environment.");
        }

        var recoveryDirectory = Path.Combine(
            approvedRoot,
            "Catalog",
            "Recovery");

        return isolatedRestore
            ? BuildDependencies(
                recoveryDirectory,
                approvedStaging)
            : CreateForDirectories(
                recoveryDirectory,
                approvedStaging);
    }

    internal static SqlBackupRecoveryDependencies
        CreateForDirectories(
            string recoveryDirectory,
            string stagingDirectory)
    {
        var dependencies = BuildDependencies(
            recoveryDirectory,
            stagingDirectory);

        dependencies.Gate.RequireSafeToStart();

        return dependencies;
    }

    private static SqlBackupRecoveryDependencies
        BuildDependencies(
            string recoveryDirectory,
            string stagingDirectory)
    {
        ValidateDirectoryChain(recoveryDirectory);
        ValidateDirectoryChain(stagingDirectory);

        var journal = new SqlBackupRecoveryJournal(
            recoveryDirectory);

        var inspector = new SqlStagingRecoveryInspector(
            stagingDirectory);

        var gate = new SqlBackupRecoveryGate(
            journal,
            inspector);

        return new SqlBackupRecoveryDependencies(
            journal,
            gate);
    }

    private static void ValidateDirectoryChain(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "AutoGarage production recovery requires Windows.");
        }

        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException(
                "Recovery directory must be fully qualified.");
        }

        var fullPath = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(directory));

        var root = Path.GetPathRoot(fullPath)
            ?? throw new InvalidDataException(
                "Directory has no filesystem root.");

        var current = root;

        ValidateComponent(current);

        var relative = Path.GetRelativePath(root, fullPath);

        if (relative == ".")
            return;

        foreach (var segment in relative.Split(
                     Path.DirectorySeparatorChar,
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            ValidateComponent(current);
        }
    }

    private static void ValidateComponent(string path)
    {
        var attributes = File.GetAttributes(path);

        if ((attributes & FileAttributes.Directory) == 0 ||
            (attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                "Unsafe recovery directory component: " +
                path);
        }
    }


    public static async Task ValidateProductionBackupConsistencyAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        cancellationToken.ThrowIfCancellationRequested();

        using var scope = services.CreateScope();

        var journal = scope.ServiceProvider
            .GetRequiredService<SqlBackupRecoveryJournal>();

        var catalog = scope.ServiceProvider
            .GetRequiredService<IBackupCatalogService>();

        var records = journal.Inspect();

        if (records.Any(x =>
            x.State is SqlBackupJournalState.Pending
                or SqlBackupJournalState.Completed
                or SqlBackupJournalState.Recovering
                or SqlBackupJournalState.Finalizing))
        {
            throw new InvalidOperationException(
                "Unresolved SQL backup journal state detected.");
        }

        var histories = await catalog.GetAllAsync(
            cancellationToken);

        var pending = histories.Where(x =>
            x.Status == BackupStatus.InProgress.ToString() ||
            x.FailureCode == "StagingFinalizationPending")
            .ToArray();

        if (pending.Length != 0)
        {
            throw new InvalidOperationException(
                "Incomplete backup catalog records detected: " +
                string.Join(", ",
                    pending.Select(x => x.BackupHistoryId)));
        }

        foreach (var record in records.Where(x =>
            x.State == SqlBackupJournalState.Finalized))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var backupName = record.BackupFileName;

            if (!string.Equals(
                    Path.GetExtension(backupName),
                    ".bak",
                    StringComparison.OrdinalIgnoreCase) ||
                !Guid.TryParseExact(
                    Path.GetFileNameWithoutExtension(backupName),
                    "N",
                    out var backupId))
            {
                throw new InvalidDataException(
                    "Invalid finalized backup identity.");
            }

            var history = await catalog.GetByIdAsync(
                backupId,
                cancellationToken);

            var expectedPackageName =
                $"{backupId:N}{Options.BackupStorageOptions.PackageExtension}";

            if (history is null ||
                history.IsDeleted ||
                history.BackupFileName != expectedPackageName ||
                history.Status != BackupStatus.Completed.ToString() ||
                !history.IsSuccessful ||
                !history.IsEncrypted ||
                !history.IsVerified ||
                !history.IncludesDatabase ||
                history.FailureCode is not null)
            {
                throw new InvalidOperationException(
                    "Finalized journal and catalog disagree: " +
                    backupId);
            }
        }
    }
}
