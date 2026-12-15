using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

public sealed class SqlBackupPathValidator
{
    private readonly string _stagingDirectory;

    public SqlBackupPathValidator(
        BackupStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "SQL backup staging requires Windows.");
        }

        if (string.IsNullOrWhiteSpace(options.RootDirectory) ||
            !Path.IsPathFullyQualified(options.RootDirectory))
        {
            throw new ArgumentException(
                "An absolute backup storage directory is required.");
        }

        _stagingDirectory = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(options.SqlStagingDirectory));

        ValidateLocalPath(_stagingDirectory);
    }

    public string CreateBackupPath(Guid backupId)
    {
        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        return Path.Combine(
            _stagingDirectory,
            $"{backupId:N}.bak");
    }

    public string ValidateForCreation(string path)
    {
        var fullPath = ValidatePath(path);

        EnsureSafeStagingDirectory();

        if (TryGetAttributes(fullPath, out _))
        {
            throw new IOException(
                "The SQL backup destination already exists.");
        }

        return fullPath;
    }

    public string ValidateExisting(string path)
    {
        var fullPath = ValidatePath(path);

        EnsureSafeStagingDirectory();

        if (!TryGetAttributes(fullPath, out var attributes))
        {
            throw new FileNotFoundException(
                "SQL backup file was not found.",
                fullPath);
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0 ||
            (attributes & FileAttributes.Directory) != 0)
        {
            throw new IOException(
                "Invalid SQL backup file.");
        }

        if (new FileInfo(fullPath).Length == 0)
        {
            throw new InvalidDataException(
                "The SQL backup file is empty.");
        }

        return fullPath;
    }

    private string ValidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) ||
            !Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException(
                "An absolute SQL backup path is required.",
                nameof(path));
        }

        ValidateLocalPath(path);

        var fullPath = Path.GetFullPath(path);

        var parent = Path.GetDirectoryName(fullPath);

        if (!string.Equals(
                parent,
                _stagingDirectory,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "SQL backup files must remain inside " +
                "the configured staging directory.");
        }

        if (!string.Equals(
                Path.GetExtension(fullPath),
                ".bak",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "SQL backup files must use the .bak extension.");
        }

        var fileName =
            Path.GetFileNameWithoutExtension(fullPath);

        if (!Guid.TryParseExact(fileName, "N", out var id) ||
            id == Guid.Empty)
        {
            throw new InvalidOperationException(
                "SQL backup filenames must contain a valid backup ID.");
        }

        return fullPath;
    }

    private void EnsureSafeStagingDirectory()
    {
        // The directory must be provisioned with restricted
        // Windows permissions before the backup engine is used.

        if (!Directory.Exists(_stagingDirectory))
        {
            throw new DirectoryNotFoundException(
                "The SQL backup staging directory has not been provisioned.");
        }

        DirectoryInfo? current =
            new DirectoryInfo(_stagingDirectory);

        while (current is not null)
        {
            var attributes =
                File.GetAttributes(current.FullName);

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "SQL backup staging cannot use symbolic links " +
                    "or directory junctions.");
            }

            current = current.Parent;
        }
    }

    private static void ValidateLocalPath(string path)
    {
        if (path.Length < 3 ||
            !char.IsAsciiLetter(path[0]) ||
            path[1] != ':' ||
            path[2] != '\\')
        {
            throw new InvalidOperationException(
                "SQL backup staging requires a local drive path.");
        }

        if (path[2..].Contains(':'))
        {
            throw new InvalidOperationException(
                "Alternate data streams are not permitted.");
        }

        var root = Path.GetPathRoot(path)
            ?? throw new InvalidOperationException(
                "Invalid SQL backup drive.");

        if (new DriveInfo(root).DriveType != DriveType.Fixed)
        {
            throw new InvalidOperationException(
                "SQL backup staging requires a fixed local drive.");
        }
    }

    public string ValidateForCleanup(string path)
    {
        var fullPath = ValidatePath(path);

        EnsureSafeStagingDirectory();

        if (TryGetAttributes(fullPath, out var attributes))
        {
            if ((attributes & FileAttributes.ReparsePoint) != 0 ||
                (attributes & FileAttributes.Directory) != 0)
            {
                throw new IOException(
                    "Unsafe SQL backup cleanup destination.");
            }
        }

        return fullPath;
    }


    private static bool TryGetAttributes(
        string path,
        out FileAttributes attributes)
    {
        try
        {
            attributes = File.GetAttributes(path);

            return true;
        }
        catch (FileNotFoundException)
        {
            attributes = default;

            return false;
        }
        catch (DirectoryNotFoundException)
        {
            attributes = default;

            return false;
        }
    }
}