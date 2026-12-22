
using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed class AutoGarageRuntimeLock : IDisposable
{
    private readonly FileStream _stream;

    private AutoGarageRuntimeLock(FileStream stream)
    {
        _stream = stream;
    }

    public static AutoGarageRuntimeLock Acquire(
        BackupStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var directory = Path.Combine(
            options.CatalogDirectory,
            "Runtime");

        var fullDirectory = Path.GetFullPath(directory);

        var current = new DirectoryInfo(fullDirectory);

        while (current is not null)
        {
            if (current.Exists &&
                (current.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Runtime lock directory cannot use reparse points.");
            }

            current = current.Parent;
        }

        Directory.CreateDirectory(fullDirectory);

        var path = Path.Combine(
            fullDirectory,
            "autogarage-runtime.lock");

        var stream = new FileStream(
            path,
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.None);

        return new AutoGarageRuntimeLock(stream);
    }

    public void Dispose()
    {
        _stream.Dispose();
    }
}
