using System.Runtime.Versioning;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups;

[SupportedOSPlatform("windows")]
public sealed class BackupStorageTests
{
    [Fact]
    public async Task S01_StorePackage_CreatesFile()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        var data = BackupTestContext.CreateData(1024);

        using var source = new MemoryStream(data);

        await context.Storage.StoreAsync(id, source);

        var path = context.GetPackagePath(id);

        Assert.True(File.Exists(path));

        Assert.Equal(
            data.LongLength,
            new FileInfo(path).Length);
    }

    [Fact]
    public async Task S02_ReadPackage_ReturnsOriginalBytes()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        var data = BackupTestContext.CreateData(4096);

        using var source = new MemoryStream(data);

        await context.Storage.StoreAsync(id, source);

        await using var stored =
            await context.Storage.OpenReadAsync(id);

        using var destination = new MemoryStream();

        await stored.CopyToAsync(destination);

        Assert.Equal(data, destination.ToArray());
    }

    [Fact]
    public async Task S03_DuplicateBackupId_IsRejected()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        var original = BackupTestContext.CreateData(1024);

        using var first = new MemoryStream(original);

        await context.Storage.StoreAsync(id, first);

        using var second = new MemoryStream(
            BackupTestContext.CreateData(1024));

        await Assert.ThrowsAsync<IOException>(() =>
            context.Storage.StoreAsync(id, second));

        var stored = await File.ReadAllBytesAsync(
            context.GetPackagePath(id));

        Assert.Equal(original, stored);
    }

    [Fact]
    public async Task S04_EmptyGuid_IsRejected()
    {
        using var context = new BackupTestContext();

        using var source = new MemoryStream(
            BackupTestContext.CreateData(100));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Storage.StoreAsync(
                Guid.Empty,
                source));
    }

    [Fact]
    public async Task S05_EmptyPackage_IsRejected()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        using var source = new MemoryStream();

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            context.Storage.StoreAsync(id, source));

        Assert.False(
            File.Exists(context.GetPackagePath(id)));

        Assert.Empty(
            Directory.GetFiles(
                context.Options.PackageDirectory));
    }

    [Fact]
    public async Task S06_ExternalCopy_IsIdentical()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        var data = BackupTestContext.CreateData(4096);

        using var source = new MemoryStream(data);

        await context.Storage.StoreAsync(id, source);

        var externalDirectory = Path.Combine(
            context.RootDirectory,
            "External");

        await context.Storage.CopyToExternalAsync(
            id,
            externalDirectory);

        var externalPath = Path.Combine(
            externalDirectory,
            $"{id:N}.agbackup");

        Assert.True(File.Exists(externalPath));

        Assert.Equal(
            data,
            await File.ReadAllBytesAsync(externalPath));
    }

    [Fact]
    public async Task S07_ExternalPathInsidePrimary_IsRejected()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        var destination = Path.Combine(
            context.Options.RootDirectory,
            "External");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Storage.CopyToExternalAsync(
                id,
                destination));
    }

    [Fact]
    public async Task S08_RelativeExternalPath_IsRejected()
    {
        using var context = new BackupTestContext();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Storage.CopyToExternalAsync(
                Guid.NewGuid(),
                "relative-backup-directory"));
    }

    [Fact]
    public async Task S09_DeletePackage_RemovesFile()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        using var source = new MemoryStream(
            BackupTestContext.CreateData(1024));

        await context.Storage.StoreAsync(id, source);

        Assert.True(
            File.Exists(context.GetPackagePath(id)));

        await context.Storage.DeleteAsync(id);

        Assert.False(
            File.Exists(context.GetPackagePath(id)));
    }

    [Fact]
    public async Task S10_CancellationDuringStorage_CleansUp()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        using var cancellation =
            new CancellationTokenSource();

        using var source =
            new InterruptedCopyStream(cancellation);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Storage.StoreAsync(
                id,
                source,
                cancellation.Token));

        Assert.False(
            File.Exists(context.GetPackagePath(id)));

        Assert.Empty(
            Directory.GetFiles(
                context.Options.PackageDirectory));
    }

    [Fact]
    public async Task S11_FailedStorage_CleansUpTemporaryFile()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        using var source =
            new InterruptedCopyStream();

        await Assert.ThrowsAsync<IOException>(() =>
            context.Storage.StoreAsync(id, source));

        Assert.False(
            File.Exists(context.GetPackagePath(id)));

        Assert.Empty(
            Directory.GetFiles(
                context.Options.PackageDirectory));
    }

    [Fact]
    public async Task S12_SymbolicLinkDirectory_IsRejected()
    {
        using var context = new BackupTestContext();

        var actualDirectory = Path.Combine(
            context.RootDirectory,
            "Actual");

        Directory.CreateDirectory(actualDirectory);

        Directory.CreateDirectory(
            context.Options.RootDirectory);

        Directory.CreateSymbolicLink(
            context.Options.PackageDirectory,
            actualDirectory);

        try
        {
            using var source = new MemoryStream(
                BackupTestContext.CreateData(100));

            await Assert.ThrowsAsync<IOException>(() =>
                context.Storage.StoreAsync(
                    Guid.NewGuid(),
                    source));

            Assert.Empty(
                Directory.GetFiles(actualDirectory));
        }
        finally
        {
            Directory.Delete(
                context.Options.PackageDirectory);
        }
    }

    private sealed class InterruptedCopyStream
        : MemoryStream
    {
        private readonly CancellationTokenSource?
            _cancellation;

        public InterruptedCopyStream(
            CancellationTokenSource? cancellation = null)
        {
            _cancellation = cancellation;
        }

        public override async Task CopyToAsync(
            Stream destination,
            int bufferSize,
            CancellationToken cancellationToken)
        {
            var data = new byte[4096];

            await destination.WriteAsync(
                data,
                cancellationToken);

            if (_cancellation is not null)
            {
                _cancellation.Cancel();

                cancellationToken
                    .ThrowIfCancellationRequested();
            }

            throw new IOException(
                "Simulated storage stream failure.");
        }
    }
}