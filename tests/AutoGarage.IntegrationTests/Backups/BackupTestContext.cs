using System.Runtime.Versioning;
using System.Security.Cryptography;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.Storage;

namespace AutoGarage.IntegrationTests.Backups;

[SupportedOSPlatform("windows")]
internal sealed class BackupTestContext : IDisposable
{
    public const string RecoveryPassphrase =
        "AutoGarage-Test-Recovery-2026!";

    public const string IncorrectPassphrase =
        "AutoGarage-Incorrect-Recovery-2026!";

    public string RootDirectory { get; }

    public BackupStorageOptions Options { get; }

    public BackupKeyProtectionService KeyProtection { get; }

    public BackupRecoveryKeyService Recovery { get; }

    public BackupEncryptionService Encryption { get; }

    public BackupStorageService Storage { get; }

    public BackupFileIntegrityService Integrity { get; }

    public string KeyFilePath =>
        Path.Combine(
            Options.KeyDirectory,
            "recovery-key.dat");

    public BackupTestContext()
    {
        RootDirectory = Path.Combine(
            Path.GetTempPath(),
            "AutoGarage.Tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(RootDirectory);

        Options = new BackupStorageOptions
        {
            RootDirectory = Path.Combine(
                RootDirectory,
                "Primary")
        };

        KeyProtection = new BackupKeyProtectionService();

        Recovery = new BackupRecoveryKeyService(
            Options,
            KeyProtection);

        Encryption = new BackupEncryptionService(
            Recovery);

        Storage = new BackupStorageService(Options);

        Integrity = new BackupFileIntegrityService();
    }

    public Task InitializeAsync(
        CancellationToken cancellationToken = default)
    {
        return Recovery.InitializeAsync(
            RecoveryPassphrase,
            cancellationToken);
    }

    public static byte[] CreateData(int size)
    {
        return RandomNumberGenerator.GetBytes(size);
    }

    public async Task<byte[]> EncryptAsync(byte[] data)
    {
        using var source = new MemoryStream(data);
        using var destination = new MemoryStream();

        await Encryption.EncryptAsync(
            source,
            destination);

        return destination.ToArray();
    }

    public async Task<byte[]> DecryptAsync(
        byte[] package,
        string? passphrase = null)
    {
        using var source = new MemoryStream(package);
        using var destination = new MemoryStream();

        await Encryption.DecryptAsync(
            source,
            destination,
            passphrase);

        return destination.ToArray();
    }

    public string GetPackagePath(Guid id)
    {
        return Path.Combine(
            Options.PackageDirectory,
            $"{id:N}.agbackup");
    }

    public void Dispose()
    {
        if (Directory.Exists(RootDirectory))
        {
            Directory.Delete(
                RootDirectory,
                recursive: true);
        }
    }
}