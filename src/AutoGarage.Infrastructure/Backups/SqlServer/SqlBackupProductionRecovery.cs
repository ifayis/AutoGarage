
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

        // Derive the actual staging directory from the
        // application's existing path validator.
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

    // Internal test seam: callers supply isolated directories.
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

        // Inspect immediately; never treat an unreadable
        // journal as an empty journal.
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
}
