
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
        SqlBackupPathValidator pathValidator)
    {
        ArgumentNullException.ThrowIfNull(pathValidator);

        var storageRoot = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.CommonApplicationData),
            "AutoGarage",
            "BackupStorage");

        var stagingDirectory = Path.Combine(
            storageRoot,
            "Temp",
            "SqlStaging");

        var configuredBackupPath =
            pathValidator.CreateBackupPath(Guid.NewGuid());

        var configuredStaging = Path.GetDirectoryName(
            Path.GetFullPath(configuredBackupPath));

        if (!string.Equals(
                Path.TrimEndingDirectorySeparator(
                    configuredStaging!),
                Path.TrimEndingDirectorySeparator(
                    Path.GetFullPath(stagingDirectory)),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The configured SQL backup staging directory " +
                "does not match the approved production location.");
        }

        return CreateForDirectories(
            Path.Combine(storageRoot, "Catalog", "Recovery"),
            stagingDirectory);
    }

    internal static SqlBackupRecoveryDependencies
        CreateForDirectories(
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

        gate.RequireSafeToStart();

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

        // Resolving this service invokes the existing production
        // path validation and recovery gate.
        var journal = scope.ServiceProvider
            .GetRequiredService<SqlBackupRecoveryJournal>();

        var catalog = scope.ServiceProvider
            .GetRequiredService<IBackupCatalogService>();

        var records = journal.Inspect();

        // Never approve a new backup while an earlier
        // plaintext operation remains unresolved.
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

        // Detect incomplete catalog entries even if the
        // corresponding journal record is missing.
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

        // Every finalized journal should have a matching,
        // successfully completed catalog record.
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
