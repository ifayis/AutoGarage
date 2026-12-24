using System.Security.Cryptography;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.Storage;

namespace AutoGarage.Restore;

internal static class OfflineRecoveryEvidence
{
    public static async Task VerifyAsync(
        BackupStorageOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Offline recovery verification requires Windows.");
        }

        var journal = new OfflineRestoreJournal(options);

        var record = journal.Inspect()
            ?? throw new InvalidOperationException(
                "No offline restore record exists.");

        if (record.RecoveryBackupId is not Guid id ||
            id == Guid.Empty ||
            id == record.BackupHistoryId ||
            record.RecoveryPackageSizeBytes is not long size ||
            size <= 0 ||
            string.IsNullOrWhiteSpace(
                record.RecoveryPackageSha256) ||
            record.RecoveryPackageSha256.Length != 64 ||
            !record.RecoveryPackageSha256.All(Uri.IsHexDigit))
        {
            throw new InvalidDataException(
                "Recovery package evidence is incomplete.");
        }

        var storage = new BackupStorageService(options);

        var keys = new BackupRecoveryKeyService(
            options,
            new BackupKeyProtectionService());

        var encryption = new BackupEncryptionService(keys);

        await using var package =
            await storage.OpenReadAsync(
                id,
                cancellationToken);

        if (!package.CanRead ||
            !package.CanSeek ||
            package.Length != size)
        {
            throw new InvalidDataException(
                "Recovery package is unreadable " +
                "or its size does not match.");
        }

        package.Position = 0;

        var digest = Convert.ToHexString(
            await SHA256.HashDataAsync(
                package,
                cancellationToken));

        if (!string.Equals(
                digest,
                record.RecoveryPackageSha256,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Recovery package checksum mismatch.");
        }

        package.Position = 0;

        await encryption.DecryptAsync(
            package,
            Stream.Null,
            recoveryPassphrase: null,
            cancellationToken: cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        Console.WriteLine(
            $"Recovery backup: {id}");

        Console.WriteLine(
            "Recovery package SHA-256 verified.");

        Console.WriteLine(
            "Recovery package authentication passed.");

        Console.WriteLine(
            "Recovery evidence verification completed.");
    }
}