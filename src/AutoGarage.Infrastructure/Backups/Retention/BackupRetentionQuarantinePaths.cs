
using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.Retention;

internal sealed class BackupRetentionQuarantinePaths
{
    private readonly BackupStorageOptions _options;

    public BackupRetentionQuarantinePaths(
        BackupStorageOptions options)
    {
        _options = options
            ?? throw new ArgumentNullException(nameof(options));
    }

    public string GetQuarantinePath(Guid backupId)
    {
        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        ValidateDirectory(
            _options.RetentionQuarantineDirectory);

        return Path.Combine(
            _options.RetentionQuarantineDirectory,
            $"{backupId:N}{BackupStorageOptions.PackageExtension}");
    }

    public string GetPackagePath(Guid backupId)
    {
        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        ValidateDirectory(_options.PackageDirectory);

        return Path.Combine(
            _options.PackageDirectory,
            $"{backupId:N}{BackupStorageOptions.PackageExtension}");
    }

    private static void ValidateDirectory(string directory)
    {
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new InvalidOperationException(
                "Retention storage path must be absolute.");
        }

        var fullPath = Path.GetFullPath(directory);

        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException(
                "Retention storage directory is not provisioned: " +
                fullPath);
        }

        for (DirectoryInfo? current =
                 new DirectoryInfo(fullPath);
             current is not null;
             current = current.Parent)
        {
            var attributes =
                File.GetAttributes(current.FullName);

            if ((attributes & FileAttributes.Directory) == 0 ||
                (attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException(
                    "Unsafe retention storage directory.");
            }
        }
    }
}
