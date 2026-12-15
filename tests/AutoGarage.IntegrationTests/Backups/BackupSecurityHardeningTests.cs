using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups;

[SupportedOSPlatform("windows")]
public sealed class BackupSecurityHardeningTests
{
    private const int ChunkSize = 1024 * 1024;

    // SH01: Cancel encryption after output has started.

    [Fact]
    public async Task SH01_MidEncryptionCancellation_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        using var cancellation =
            new CancellationTokenSource();

        using var source = new MemoryStream(
            BackupTestContext.CreateData(ChunkSize * 3));

        using var destination = new CancelOnWriteStream(
            cancellation,
            ChunkSize);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Encryption.EncryptAsync(
                source,
                destination,
                cancellation.Token));

        Assert.True(cancellation.IsCancellationRequested);

        Assert.True(destination.Length >= ChunkSize);

        // Partial encrypted output must not be recoverable
        // as a complete package.

        var incompletePackage = destination.ToArray();

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => context.DecryptAsync(incompletePackage));
    }

    // SH02: Cancel decryption after plaintext has been written.

    [Fact]
    public async Task SH02_MidDecryptionCancellation_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var original =
            BackupTestContext.CreateData(ChunkSize * 3);

        var package =
            await context.EncryptAsync(original);

        using var cancellation =
            new CancellationTokenSource();

        using var source = new MemoryStream(package);

        using var destination = new CancelOnWriteStream(
            cancellation,
            ChunkSize);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Encryption.DecryptAsync(
                source,
                destination,
                recoveryPassphrase: null,
                cancellationToken: cancellation.Token));

        Assert.True(cancellation.IsCancellationRequested);

        Assert.True(destination.Length > 0);

        Assert.True(
            destination.Length < original.LongLength);
    }

    // SH03: Cancel checksum calculation after reading data.

    [Fact]
    public async Task SH03_MidChecksumCancellation_IsRejected()
    {
        using var context = new BackupTestContext();

        using var cancellation =
            new CancellationTokenSource();

        using var source = new CancelOnReadStream(
            BackupTestContext.CreateData(ChunkSize * 3),
            cancellation);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Integrity.ComputeSha256Async(
                source,
                cancellation.Token));

        Assert.True(cancellation.IsCancellationRequested);

        Assert.True(source.Position > 0);

        Assert.True(source.Position < source.Length);
    }

    // SH04: Directory junction rejection.

    [Fact]
    public async Task SH04_DirectoryJunction_IsRejected()
    {
        using var context = new BackupTestContext();

        var actualDirectory = Path.Combine(
            context.RootDirectory,
            "JunctionTarget");

        Directory.CreateDirectory(actualDirectory);

        Directory.CreateDirectory(
            context.Options.RootDirectory);

        var junctionPath =
            context.Options.PackageDirectory;

        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments =
                $"/d /c mklink /J \"{junctionPath}\" " +
                $"\"{actualDirectory}\"",

            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException(
                "Could not start junction creation process.");

        var outputTask =
            process.StandardOutput.ReadToEndAsync();

        var errorTask =
            process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        var output = await outputTask;
        var error = await errorTask;

        try
        {
            Assert.True(
                process.ExitCode == 0,
                $"Junction creation failed: {output} {error}");

            Assert.True(
                (File.GetAttributes(junctionPath) &
                 FileAttributes.ReparsePoint) != 0);

            using var source = new MemoryStream(
                BackupTestContext.CreateData(1024));

            await Assert.ThrowsAsync<IOException>(() =>
                context.Storage.StoreAsync(
                    Guid.NewGuid(),
                    source));

            Assert.Empty(
                Directory.GetFiles(actualDirectory));
        }
        finally
        {
            if (Directory.Exists(junctionPath))
            {
                Directory.Delete(junctionPath);
            }
        }
    }

    // SH05: Concurrent recovery key initialization.

    [Fact]
    public async Task SH05_ConcurrentKeyInitialization_OnlyOneSucceeds()
    {
        using var context = new BackupTestContext();

        using var start = new SemaphoreSlim(0, 2);

        async Task<bool> Initialize()
        {
            await start.WaitAsync();

            try
            {
                await context.InitializeAsync();

                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        var first = Task.Run(Initialize);
        var second = Task.Run(Initialize);

        start.Release(2);

        var results =
            await Task.WhenAll(first, second);

        Assert.Single(
            results.Where(result => result));

        Assert.True(context.Recovery.IsInitialized);

        Assert.Single(
            Directory.GetFiles(
                context.Options.KeyDirectory));

        // Confirm that the winning key is usable.

        var original =
            BackupTestContext.CreateData(4096);

        var package =
            await context.EncryptAsync(original);

        Assert.Equal(
            original,
            await context.DecryptAsync(package));
    }

    // SH06: Concurrent publication of the same backup ID.

    [Fact]
    public async Task SH06_ConcurrentStorage_OnlyOneSucceeds()
    {
        using var context = new BackupTestContext();

        var id = Guid.NewGuid();

        var firstData =
            BackupTestContext.CreateData(ChunkSize);

        var secondData =
            BackupTestContext.CreateData(ChunkSize);

        using var start = new SemaphoreSlim(0, 2);

        async Task<bool> Store(byte[] data)
        {
            await start.WaitAsync();

            using var source = new MemoryStream(data);

            try
            {
                await context.Storage.StoreAsync(
                    id,
                    source);

                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        var first = Task.Run(() => Store(firstData));

        var second = Task.Run(() => Store(secondData));

        start.Release(2);

        var results =
            await Task.WhenAll(first, second);

        Assert.Single(
            results.Where(result => result));

        var stored = await File.ReadAllBytesAsync(
            context.GetPackagePath(id));

        var expected =
            results[0] ? firstData : secondData;

        Assert.Equal(expected, stored);

        Assert.Single(
            Directory.GetFiles(
                context.Options.PackageDirectory));
    }

    // SH07: Full encrypted backup storage round-trip.

    [Fact]
    public async Task SH07_EncryptedStorage_RoundTrip()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var id = Guid.NewGuid();

        var original =
            BackupTestContext.CreateData(
                (ChunkSize * 2) + 500);

        var package =
            await context.EncryptAsync(original);

        using var packageStream =
            new MemoryStream(package);

        await context.Storage.StoreAsync(
            id,
            packageStream);

        string expectedChecksum;

        using (var checksumSource =
               new MemoryStream(package))
        {
            expectedChecksum =
                await context.Integrity.ComputeSha256Async(
                    checksumSource);
        }

        await using (var stored =
                     await context.Storage.OpenReadAsync(id))
        {
            Assert.True(
                await context.Integrity.VerifySha256Async(
                    stored,
                    expectedChecksum));
        }

        await using var encrypted =
            await context.Storage.OpenReadAsync(id);

        using var recovered = new MemoryStream();

        await context.Encryption.DecryptAsync(
            encrypted,
            recovered,
            recoveryPassphrase: null);

        Assert.Equal(
            original,
            recovered.ToArray());
    }

    // SH08: External encrypted backup recovery.

    [Fact]
    public async Task SH08_ExternalBackup_RecoversWithoutLocalKey()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var id = Guid.NewGuid();

        var original =
            BackupTestContext.CreateData(ChunkSize + 100);

        var package =
            await context.EncryptAsync(original);

        using (var source = new MemoryStream(package))
        {
            await context.Storage.StoreAsync(
                id,
                source);
        }

        var externalDirectory = Path.Combine(
            context.RootDirectory,
            "External");

        await context.Storage.CopyToExternalAsync(
            id,
            externalDirectory);

        var externalPath = Path.Combine(
            externalDirectory,
            $"{id:N}.agbackup");

        // Simulate losing primary storage and local keys.

        await context.Storage.DeleteAsync(id);

        File.Delete(context.KeyFilePath);

        Assert.False(
            File.Exists(context.GetPackagePath(id)));

        Assert.False(
            File.Exists(context.KeyFilePath));

        using var replacementContext =
            new BackupTestContext();

        await using var externalPackage =
            File.OpenRead(externalPath);

        using var recovered = new MemoryStream();

        await replacementContext.Encryption.DecryptAsync(
            externalPackage,
            recovered,
            BackupTestContext.RecoveryPassphrase);

        Assert.Equal(
            original,
            recovered.ToArray());
    }

    // SH09: Recovery envelope authentication.

    [Fact]
    public async Task SH09_ModifiedRecoveryEnvelope_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await context.EncryptAsync(
            BackupTestContext.CreateData(4096));

        // Version 1 recovery envelope starts at byte 12.

        package[12] ^= 0xFF;

        await Assert.ThrowsAnyAsync<CryptographicException>(
            () => context.DecryptAsync(
                package,
                BackupTestContext.RecoveryPassphrase));
    }

    // SH10: Corrupted final authentication tag.

    [Fact]
    public async Task SH10_ModifiedFinalTag_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await context.EncryptAsync(
            BackupTestContext.CreateData(ChunkSize + 100));

        package[^1] ^= 0xFF;

        await Assert.ThrowsAnyAsync<CryptographicException>(
            () => context.DecryptAsync(package));
    }

    // Test-only stream that cancels after output is written.

    private sealed class CancelOnWriteStream : MemoryStream
    {
        private readonly CancellationTokenSource _cancellation;

        private readonly long _cancelAfterBytes;

        public CancelOnWriteStream(
            CancellationTokenSource cancellation,
            long cancelAfterBytes)
        {
            _cancellation = cancellation;

            _cancelAfterBytes = cancelAfterBytes;
        }

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            base.Write(buffer.Span);

            CancelIfRequired();

            return ValueTask.CompletedTask;
        }

        public override Task WriteAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            base.Write(buffer, offset, count);

            CancelIfRequired();

            return Task.CompletedTask;
        }

        private void CancelIfRequired()
        {
            if (Length >= _cancelAfterBytes)
            {
                _cancellation.Cancel();
            }
        }
    }

    // Test-only stream that cancels after a successful read.

    private sealed class CancelOnReadStream : MemoryStream
    {
        private readonly CancellationTokenSource _cancellation;

        public CancelOnReadStream(
            byte[] data,
            CancellationTokenSource cancellation)
            : base(data)
        {
            _cancellation = cancellation;
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var read = base.Read(buffer.Span);

            if (read > 0)
            {
                _cancellation.Cancel();
            }

            return ValueTask.FromResult(read);
        }

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var read = base.Read(
                buffer,
                offset,
                count);

            if (read > 0)
            {
                _cancellation.Cancel();
            }

            return Task.FromResult(read);
        }
    }
}