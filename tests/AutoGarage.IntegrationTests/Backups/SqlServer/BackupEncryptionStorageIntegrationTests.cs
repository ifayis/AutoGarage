
using System.Security.Cryptography;
using System.Text;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.Storage;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class BackupEncryptionStorageIntegrationTests
{
    [Fact]
    public async Task EncryptedPackage_StoredAndRecoveredSuccessfully()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var root = Path.Combine(
            @"C:\AutoGarage-BackupE2E-Test",
            Guid.NewGuid().ToString("N"));

        var options = new BackupStorageOptions
        {
            RootDirectory = root
        };

        Directory.CreateDirectory(options.KeyDirectory);
        Directory.CreateDirectory(options.PackageDirectory);

        var keyProtection = new BackupKeyProtectionService();

        var keys = new BackupRecoveryKeyService(
            options, keyProtection);

        var passphrase = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));

        await keys.InitializeAsync(passphrase);

        Assert.True(keys.IsInitialized);

        var encryption = new BackupEncryptionService(keys);
        var storage = new BackupStorageService(options);

        var backupId = Guid.NewGuid();

        var original = Encoding.UTF8.GetBytes(
            "AutoGarage isolated backup encryption test.");

        await using (var plaintext = new MemoryStream(original))
        await using (var encrypted = new MemoryStream())
        {
            await encryption.EncryptAsync(
                plaintext, encrypted);

            Assert.True(encrypted.Length > 0);

            encrypted.Position = 0;

            await storage.StoreAsync(
                backupId, encrypted);
        }

        var packagePath = Path.Combine(
            options.PackageDirectory,
            $"{backupId:N}{BackupStorageOptions.PackageExtension}");

        Assert.True(File.Exists(packagePath));

        await using (var stored =
            await storage.OpenReadAsync(backupId))
        await using (var recovered = new MemoryStream())
        {
            await encryption.DecryptAsync(
                stored,
                recovered,
                recoveryPassphrase: null);

            Assert.Equal(
                original,
                recovered.ToArray());
        }

        await using (var stored =
            await storage.OpenReadAsync(backupId))
        await using (var recovered = new MemoryStream())
        {
            await encryption.DecryptAsync(
                stored,
                recovered,
                recoveryPassphrase: passphrase);

            Assert.Equal(
                original,
                recovered.ToArray());
        }

    }
}
