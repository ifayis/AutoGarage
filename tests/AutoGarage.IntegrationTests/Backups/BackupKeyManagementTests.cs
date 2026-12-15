using System.Runtime.Versioning;
using System.Security.Cryptography;
using AutoGarage.Infrastructure.Backups.Security;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups;

[SupportedOSPlatform("windows")]
public sealed class BackupKeyManagementTests
{
    [Fact]
    public void K01_DpapiProtection_RoundTrip()
    {
        using var context = new BackupTestContext();

        var original = BackupTestContext.CreateData(32);

        var protectedData =
            context.KeyProtection.Protect(original);

        var recovered =
            context.KeyProtection.Unprotect(protectedData);

        Assert.False(original.SequenceEqual(protectedData));
        Assert.Equal(original, recovered);
    }

    [Fact]
    public void K02_ModifiedDpapiData_IsRejected()
    {
        using var context = new BackupTestContext();

        var original = BackupTestContext.CreateData(32);

        var protectedData =
            context.KeyProtection.Protect(original);

        protectedData[protectedData.Length / 2] ^= 0xFF;

        Assert.ThrowsAny<CryptographicException>(() =>
            context.KeyProtection.Unprotect(protectedData));
    }

    [Fact]
    public async Task K03_InitializeRecoveryKey_CreatesFile()
    {
        using var context = new BackupTestContext();

        Assert.False(context.Recovery.IsInitialized);

        await context.InitializeAsync();

        Assert.True(context.Recovery.IsInitialized);
        Assert.True(File.Exists(context.KeyFilePath));

        Assert.True(
            new FileInfo(context.KeyFilePath).Length > 0);
    }

    [Fact]
    public async Task K04_DuplicateInitialization_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var original =
            await File.ReadAllBytesAsync(context.KeyFilePath);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.InitializeAsync());

        var current =
            await File.ReadAllBytesAsync(context.KeyFilePath);

        Assert.Equal(original, current);
    }

    [Fact]
    public async Task K05_ShortPassphrase_IsRejected()
    {
        using var context = new BackupTestContext();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Recovery.InitializeAsync(
                new string('a', 15)));

        Assert.False(context.Recovery.IsInitialized);
    }

    [Fact]
    public async Task K06_LongPassphrase_IsRejected()
    {
        using var context = new BackupTestContext();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Recovery.InitializeAsync(
                new string('a', 1025)));

        Assert.False(context.Recovery.IsInitialized);
    }

    [Fact]
    public async Task K07_CancelledInitialization_CreatesNoKey()
    {
        using var context = new BackupTestContext();

        using var cancellation = new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.InitializeAsync(cancellation.Token));

        Assert.False(File.Exists(context.KeyFilePath));
    }

    [Fact]
    public async Task K08_MissingRecoveryKey_RejectsEncryption()
    {
        using var context = new BackupTestContext();

        using var source = new MemoryStream(
            BackupTestContext.CreateData(100));

        using var destination = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Encryption.EncryptAsync(
                source,
                destination));

        Assert.Equal(0L, destination.Length);
    }

    [Fact]
    public async Task K09_NewServiceInstance_LoadsExistingKey()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var original = BackupTestContext.CreateData(4096);

        var package = await context.EncryptAsync(original);

        var newRecoveryService =
            new BackupRecoveryKeyService(
                context.Options,
                new BackupKeyProtectionService());

        var newEncryptionService =
            new BackupEncryptionService(newRecoveryService);

        using var source = new MemoryStream(package);
        using var destination = new MemoryStream();

        await newEncryptionService.DecryptAsync(
            source,
            destination,
            recoveryPassphrase: null);

        Assert.Equal(original, destination.ToArray());
    }
}