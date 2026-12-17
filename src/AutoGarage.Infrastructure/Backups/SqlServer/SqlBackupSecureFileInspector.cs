
using System;
using System.IO;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupSecureFileInspector
{
    private readonly string _stagingDirectory;

    private readonly SqlBackupWindowsFileIdentityReader
        _identityReader = new();

    internal SqlBackupSecureFileInspector(
        string stagingDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            stagingDirectory);

        if (!Path.IsPathFullyQualified(stagingDirectory))
        {
            throw new ArgumentException(
                "Staging directory must be fully qualified.",
                nameof(stagingDirectory));
        }

        _stagingDirectory =
            Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(stagingDirectory));
    }

    public SqlBackupWindowsFileIdentity Inspect(
        string backupPath)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Secure file inspection requires Windows.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(
            backupPath);

        if (!Path.IsPathFullyQualified(backupPath))
        {
            throw new ArgumentException(
                "Backup path must be fully qualified.",
                nameof(backupPath));
        }

        var fullPath = Path.GetFullPath(backupPath);

        // Validate every parent component from the volume
        // root to staging. No junctions or symlinks allowed.
        ValidateDirectoryChain(_stagingDirectory);

        var parent = Path.TrimEndingDirectorySeparator(
            Path.GetDirectoryName(fullPath)
            ?? throw new InvalidDataException(
                "Backup path has no parent."));

        // Exact parent only. No child directories.
        if (!string.Equals(
                parent,
                _stagingDirectory,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Backup file is outside the authorized " +
                "SQL staging directory.");
        }

        var fileName = Path.GetFileName(fullPath);

        if (!fileName.EndsWith(
                ".bak",
                StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParseExact(
                fileName[..^4],
                "N",
                out _))
        {
            throw new InvalidDataException(
                "Backup filename is not a valid GUID .bak.");
        }

        var attributes = File.GetAttributes(fullPath);

        if ((attributes & FileAttributes.ReparsePoint) != 0 ||
            (attributes & FileAttributes.Directory) != 0)
        {
            throw new InvalidDataException(
                "Backup path is not a regular file.");
        }

        // No FileShare.Delete or FileShare.Write.
        // While this handle is held, compatible Windows
        // callers cannot replace/delete/write the file.
        using var handle = File.OpenHandle(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            FileOptions.None);

        return _identityReader.Read(handle);
    }

    public void RequireSameIdentity(
        string backupPath,
        SqlBackupWindowsFileIdentity expected)
    {
        ArgumentNullException.ThrowIfNull(expected);

        var current = Inspect(backupPath);

        if (current.VolumeSerialNumber !=
                expected.VolumeSerialNumber ||
            current.FileIndex != expected.FileIndex)
        {
            throw new InvalidOperationException(
                "The staging file identity has changed. " +
                "Recovery must be deferred.");
        }
    }

    private static void ValidateDirectoryChain(
        string directory)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(directory));

        var root = Path.GetPathRoot(fullPath)
            ?? throw new InvalidDataException(
                "Staging directory has no filesystem root.");

        var rootAttributes = File.GetAttributes(root);

        if ((rootAttributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                "Filesystem root is a reparse point.");
        }

        var relative = Path.GetRelativePath(root, fullPath);

        var current = root;

        if (relative == ".")
            return;

        foreach (var segment in relative.Split(
                     Path.DirectorySeparatorChar,
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);

            var attributes = File.GetAttributes(current);

            if ((attributes & FileAttributes.Directory) == 0 ||
                (attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException(
                    "Unsafe directory component detected: " +
                    current);
            }
        }
    }
}
