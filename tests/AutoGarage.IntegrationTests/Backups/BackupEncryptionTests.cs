using System.Runtime.Versioning;
using System.Security.Cryptography;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups;

[SupportedOSPlatform("windows")]
public sealed class BackupEncryptionTests
{
    [Theory]
    [InlineData(128)]
    [InlineData(0)]
    [InlineData(1024 * 1024)]
    [InlineData((1024 * 1024) + 1)]
    [InlineData((3 * 1024 * 1024) + 500)]
    public async Task E01_To_E05_EncryptionRoundTrip(
        int dataSize)
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var original =
            BackupTestContext.CreateData(dataSize);

        var package =
            await context.EncryptAsync(original);

        var recovered =
            await context.DecryptAsync(package);

        Assert.NotEmpty(package);
        Assert.Equal(original, recovered);
    }

    [Fact]
    public async Task E06_SameInput_ProducesDifferentPackages()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var original = BackupTestContext.CreateData(4096);

        var firstPackage =
            await context.EncryptAsync(original);

        var secondPackage =
            await context.EncryptAsync(original);

        Assert.False(
            firstPackage.SequenceEqual(secondPackage));

        Assert.Equal(
            original,
            await context.DecryptAsync(firstPackage));

        Assert.Equal(
            original,
            await context.DecryptAsync(secondPackage));
    }

    [Fact]
    public async Task E07_PassphraseRecovery_Succeeds()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var original = BackupTestContext.CreateData(8192);

        var package =
            await context.EncryptAsync(original);

        var recovered =
            await context.DecryptAsync(
                package,
                BackupTestContext.RecoveryPassphrase);

        Assert.Equal(original, recovered);
    }

    [Fact]
    public async Task E08_RecoveryWithoutLocalKey_Succeeds()
    {
        using var originalContext =
            new BackupTestContext();

        await originalContext.InitializeAsync();

        var original =
            BackupTestContext.CreateData(8192);

        var package =
            await originalContext.EncryptAsync(original);

        using var replacementContext =
            new BackupTestContext();

        Assert.False(
            replacementContext.Recovery.IsInitialized);

        File.Delete(originalContext.KeyFilePath);

        Assert.False(
            File.Exists(originalContext.KeyFilePath));

        var recovered =
            await replacementContext.DecryptAsync(
                package,
                BackupTestContext.RecoveryPassphrase);

        Assert.Equal(original, recovered);

        Assert.False(
            replacementContext.Recovery.IsInitialized);
    }

    [Fact]
    public async Task E09_IncorrectPassphrase_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await context.EncryptAsync(
            BackupTestContext.CreateData(1024));

        await Assert.ThrowsAnyAsync<CryptographicException>(
            () => context.DecryptAsync(
                package,
                BackupTestContext.IncorrectPassphrase));
    }

    [Fact]
    public async Task E10_SameSourceAndDestination_IsRejected()
    {
        using var context = new BackupTestContext();

        using var stream = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Encryption.EncryptAsync(
                stream,
                stream));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Encryption.DecryptAsync(
                stream,
                stream,
                recoveryPassphrase: null));
    }

    [Fact]
    public async Task E11_CancelledEncryption_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        using var source = new MemoryStream(
            BackupTestContext.CreateData(1024));

        using var destination = new MemoryStream();

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Encryption.EncryptAsync(
                source,
                destination,
                cancellation.Token));

        Assert.Equal(0L, destination.Length);
    }

    [Fact]
    public async Task E12_CancelledDecryption_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await context.EncryptAsync(
            BackupTestContext.CreateData(1024));

        using var source = new MemoryStream(package);
        using var destination = new MemoryStream();

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Encryption.DecryptAsync(
                source,
                destination,
                recoveryPassphrase: null,
                cancellationToken: cancellation.Token));

        Assert.Equal(0L, destination.Length);
    }
}