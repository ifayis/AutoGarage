
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups.Retention;

internal sealed class BackupRetentionMovePreflight
{
    private readonly BackupRetentionQuarantinePaths _paths;
    private readonly SqlBackupWindowsFileIdentityReader
        _identityReader = new();

    public BackupRetentionMovePreflight(
        BackupRetentionQuarantinePaths paths)
    {
        _paths = paths ??
            throw new ArgumentNullException(nameof(paths));
    }

    internal SqlBackupWindowsFileIdentity Verify(
        Guid backupId)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Retention quarantine requires Windows.");
        }

        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        var sourcePath = _paths.GetPackagePath(backupId);
        var destinationPath =
            _paths.GetQuarantinePath(backupId);

        if (File.Exists(destinationPath) ||
            Directory.Exists(destinationPath))
        {
            throw new IOException(
                "Quarantine destination already exists.");
        }

        if (!string.Equals(
                Path.GetPathRoot(sourcePath),
                Path.GetPathRoot(destinationPath),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Package and quarantine must be on the same volume.");
        }

        var attributes = File.GetAttributes(sourcePath);

        if ((attributes & FileAttributes.ReparsePoint) != 0 ||
            (attributes & FileAttributes.Directory) != 0)
        {
            throw new InvalidDataException(
                "Unsafe retention source file.");
        }

        using var source = new FileStream(
            sourcePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.None);

        var identity = _identityReader.Read(
            source.SafeFileHandle);

        if (identity.SizeBytes <= 0)
        {
            throw new InvalidDataException(
                "Retention source package is empty.");
        }

        return identity;
    }
}
