using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.Storage;

public sealed class BackupStorageService : IBackupStorageService
{
    private readonly BackupStorageOptions _options;

    public BackupStorageService(BackupStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.RootDirectory) ||
            !Path.IsPathFullyQualified(options.RootDirectory))
        {
            throw new ArgumentException(
                "Backup storage requires an absolute root directory.",
                nameof(options));
        }

        _options = new BackupStorageOptions
        {
            RootDirectory = Path.GetFullPath(options.RootDirectory)
        };
    }

    public Task<Stream> OpenReadAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = GetPackagePath(id);

        EnsureSafeDirectory(_options.PackageDirectory);
        EnsureSafeFile(path);

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BackupStorageOptions.BufferSize,
            FileOptions.Asynchronous |
            FileOptions.SequentialScan);

        return Task.FromResult(stream);
    }

    public async Task StoreAsync(
        Guid id,
        Stream encryptedPackage,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encryptedPackage);

        if (!encryptedPackage.CanRead)
        {
            throw new ArgumentException(
                "The backup package stream must be readable.",
                nameof(encryptedPackage));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var finalPath = GetPackagePath(id);

        EnsureSafeDirectory(_options.PackageDirectory);

        await WriteAtomicallyAsync(
            encryptedPackage,
            finalPath,
            cancellationToken);
    }

    public async Task CopyToExternalAsync(
        Guid id,
        string destinationDirectory,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        if (string.IsNullOrWhiteSpace(destinationDirectory))
        {
            throw new ArgumentException(
                "External backup directory is required.",
                nameof(destinationDirectory));
        }

        if (!Path.IsPathFullyQualified(destinationDirectory))
        {
            throw new ArgumentException(
                "External backup directory must be an absolute path.",
                nameof(destinationDirectory));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var externalDirectory =
            Path.GetFullPath(destinationDirectory);

        var rootDirectory =
            Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(_options.RootDirectory));

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        var normalizedExternalDirectory =
            Path.TrimEndingDirectorySeparator(externalDirectory);

        if (normalizedExternalDirectory.Equals(
                rootDirectory, comparison) ||
            normalizedExternalDirectory.StartsWith(
                rootDirectory + Path.DirectorySeparatorChar,
                comparison))
        {
            throw new InvalidOperationException(
                "External backup storage must be outside " +
                "the primary backup storage directory.");
        }

        EnsureSafeDirectory(externalDirectory);

        var destinationPath = Path.Combine(
            externalDirectory,
            GetPackageFileName(id));

        await using var source =
            await OpenReadAsync(id, cancellationToken);

        await WriteAtomicallyAsync(
            source,
            destinationPath,
            cancellationToken);
    }

    public Task DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = GetPackagePath(id);

        EnsureSafeDirectory(_options.PackageDirectory);
        EnsureSafeFile(path);

        File.Delete(path);

        return Task.CompletedTask;
    }

    private string GetPackagePath(Guid id)
    {
        ValidateId(id);

        return Path.Combine(
            _options.PackageDirectory,
            GetPackageFileName(id));
    }

    private static string GetPackageFileName(Guid id)
    {
        ValidateId(id);

        return $"{id:N}{BackupStorageOptions.PackageExtension}";
    }

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(id));
        }
    }

    private static async Task WriteAtomicallyAsync(
        Stream source,
        string finalPath,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(finalPath)
            ?? throw new InvalidOperationException(
                "Invalid backup destination.");

        EnsureSafeDirectory(directory);
        EnsureSafeFile(finalPath);

        if (File.Exists(finalPath))
        {
            throw new IOException(
                "A backup package with this ID already exists.");
        }

        var temporaryPath = Path.Combine(
            directory,
            $".{Guid.NewGuid():N}.partial");

        try
        {
            await using (var destination = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BackupStorageOptions.BufferSize,
                FileOptions.Asynchronous |
                FileOptions.SequentialScan))
            {
                await source.CopyToAsync(
                    destination,
                    BackupStorageOptions.BufferSize,
                    cancellationToken);

                if (destination.Length == 0)
                {
                    throw new InvalidDataException(
                        "The backup package cannot be empty.");
                }

                await destination.FlushAsync(cancellationToken);

                destination.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();

            File.Move(
                temporaryPath,
                finalPath,
                overwrite: false);
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
        }
    }

    private static void EnsureSafeDirectory(string directory)
    {
        var fullPath = Path.GetFullPath(directory);

        RejectReparsePoints(fullPath);

        Directory.CreateDirectory(fullPath);

        RejectReparsePoints(fullPath);
    }

    private static void RejectReparsePoints(string directory)
    {
        DirectoryInfo? current = new DirectoryInfo(directory);

        while (current is not null)
        {
            if (current.Exists &&
                (current.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Backup storage cannot use symbolic links " +
                    "or directory junctions.");
            }

            current = current.Parent;
        }
    }

    private static void EnsureSafeFile(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Backup files cannot be symbolic links.");
            }

            if ((attributes & FileAttributes.Directory) != 0)
            {
                throw new IOException(
                    "The backup file path points to a directory.");
            }
        }
        catch (FileNotFoundException)
        {
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    private static void TryDeleteTemporaryFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}