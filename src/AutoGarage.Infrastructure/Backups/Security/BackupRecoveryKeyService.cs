using System.Runtime.Versioning;
using System.Security.Cryptography;
using AutoGarage.Infrastructure.Backups.Format;
using AutoGarage.Infrastructure.Backups.Options;

namespace AutoGarage.Infrastructure.Backups.Security;

[SupportedOSPlatform("windows")]
public sealed class BackupRecoveryKeyService
{
    private readonly BackupKeyProtectionService _protection;

    private readonly string _keyDirectory;

    private readonly string _keyFilePath;

    private static readonly byte[] RecoveryContext =
        "AutoGarage.RecoveryMasterKey.v1"u8.ToArray();

    public BackupRecoveryKeyService(
        BackupStorageOptions options,
        BackupKeyProtectionService protection)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(protection);

        _protection = protection;

        _keyDirectory =
            Path.GetFullPath(options.KeyDirectory);

        _keyFilePath = Path.Combine(
            _keyDirectory,
            "recovery-key.dat");
    }

    public bool IsInitialized =>
        File.Exists(_keyFilePath);

    public async Task InitializeAsync(
        string recoveryPassphrase,
        CancellationToken cancellationToken = default)
    {
        ValidatePassphrase(recoveryPassphrase);

        cancellationToken.ThrowIfCancellationRequested();

        EnsureSafeDirectory();

        if (File.Exists(_keyFilePath))
        {
            throw new InvalidOperationException(
                "Backup recovery keys are already initialized.");
        }

        var masterKey =
            RandomNumberGenerator.GetBytes(
                BackupPackageFormat.KeySize);

        byte[]? protectedMaterial = null;

        byte[]? keyMaterial = null;

        var temporaryPath = Path.Combine(
            _keyDirectory,
            $".{Guid.NewGuid():N}.partial");

        try
        {
            var envelope = CreateRecoveryEnvelope(
                masterKey,
                recoveryPassphrase);

            keyMaterial = new byte[
                BackupPackageFormat.KeySize +
                BackupPackageFormat.RecoveryEnvelopeSize];

            masterKey.CopyTo(keyMaterial, 0);

            envelope.CopyTo(
                keyMaterial,
                BackupPackageFormat.KeySize);

            protectedMaterial =
                _protection.Protect(keyMaterial);

            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.Asynchronous))
            {
                await stream.WriteAsync(
                    protectedMaterial,
                    cancellationToken);

                await stream.FlushAsync(
                    cancellationToken);

                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();

            File.Move(
                temporaryPath,
                _keyFilePath,
                overwrite: false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(masterKey);

            if (keyMaterial is not null)
            {
                CryptographicOperations.ZeroMemory(
                    keyMaterial);
            }

            if (protectedMaterial is not null)
            {
                CryptographicOperations.ZeroMemory(
                    protectedMaterial);
            }

            TryDelete(temporaryPath);
        }
    }

    internal async Task<(
        byte[] MasterKey,
        byte[] RecoveryEnvelope)> LoadLocalKeyAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        EnsureSafeDirectory();

        if (!File.Exists(_keyFilePath))
        {
            throw new InvalidOperationException(
                "Backup recovery keys have not been initialized.");
        }

        var fileInfo = new FileInfo(_keyFilePath);

        if ((fileInfo.Attributes &
             FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                "Invalid recovery key file.");
        }

        byte[] protectedMaterial;

        await using (var stream = new FileStream(
            _keyFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            4096,
            FileOptions.Asynchronous))
        {
            if (stream.Length <= 0 ||
                stream.Length > 64 * 1024)
            {
                throw new InvalidDataException(
                    "Invalid recovery key file size.");
            }

            protectedMaterial =
                new byte[(int)stream.Length];

            await stream.ReadExactlyAsync(
                protectedMaterial,
                cancellationToken);
        }

        byte[]? material = null;

        try
        {
            material = _protection.Unprotect(
                protectedMaterial);

            var expectedLength =
                BackupPackageFormat.KeySize +
                BackupPackageFormat.RecoveryEnvelopeSize;

            if (material.Length != expectedLength)
            {
                throw new InvalidDataException(
                    "Invalid recovery key material.");
            }

            var masterKey = material
                .AsSpan(0, BackupPackageFormat.KeySize)
                .ToArray();

            var envelope = material
                .AsSpan(BackupPackageFormat.KeySize)
                .ToArray();

            return (masterKey, envelope);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(
                protectedMaterial);

            if (material is not null)
            {
                CryptographicOperations.ZeroMemory(
                    material);
            }
        }
    }

    internal static byte[] RecoverMasterKey(
        byte[] envelope,
        string recoveryPassphrase)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        ValidatePassphrase(recoveryPassphrase);

        if (envelope.Length !=
            BackupPackageFormat.RecoveryEnvelopeSize)
        {
            throw new InvalidDataException(
                "Invalid recovery envelope.");
        }

        var salt = envelope.AsSpan(
            0,
            BackupPackageFormat.SaltSize);

        var nonce = envelope.AsSpan(
            BackupPackageFormat.SaltSize,
            BackupPackageFormat.NonceSize);

        var ciphertextOffset =
            BackupPackageFormat.SaltSize +
            BackupPackageFormat.NonceSize;

        var ciphertext = envelope.AsSpan(
            ciphertextOffset,
            BackupPackageFormat.KeySize);

        var tag = envelope.AsSpan(
            ciphertextOffset +
            BackupPackageFormat.KeySize,
            BackupPackageFormat.TagSize);

        var derivedKey = Rfc2898DeriveBytes.Pbkdf2(
            recoveryPassphrase,
            salt,
            BackupPackageFormat.Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            BackupPackageFormat.KeySize);

        var masterKey =
            new byte[BackupPackageFormat.KeySize];

        try
        {
            using var aes = new AesGcm(
                derivedKey,
                BackupPackageFormat.TagSize);

            aes.Decrypt(
                nonce,
                ciphertext,
                tag,
                masterKey,
                RecoveryContext);

            return masterKey;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(
                masterKey);

            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(
                derivedKey);
        }
    }

    private static byte[] CreateRecoveryEnvelope(
        byte[] masterKey,
        string recoveryPassphrase)
    {
        var salt = RandomNumberGenerator.GetBytes(
            BackupPackageFormat.SaltSize);

        var nonce = RandomNumberGenerator.GetBytes(
            BackupPackageFormat.NonceSize);

        var derivedKey = Rfc2898DeriveBytes.Pbkdf2(
            recoveryPassphrase,
            salt,
            BackupPackageFormat.Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            BackupPackageFormat.KeySize);

        var ciphertext =
            new byte[BackupPackageFormat.KeySize];

        var tag =
            new byte[BackupPackageFormat.TagSize];

        try
        {
            using var aes = new AesGcm(
                derivedKey,
                BackupPackageFormat.TagSize);

            aes.Encrypt(
                nonce,
                masterKey,
                ciphertext,
                tag,
                RecoveryContext);

            var envelope =
                new byte[
                    BackupPackageFormat.RecoveryEnvelopeSize];

            var offset = 0;

            salt.CopyTo(envelope, offset);
            offset += salt.Length;

            nonce.CopyTo(envelope, offset);
            offset += nonce.Length;

            ciphertext.CopyTo(envelope, offset);
            offset += ciphertext.Length;

            tag.CopyTo(envelope, offset);

            return envelope;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(
                derivedKey);
        }
    }

    private static void ValidatePassphrase(
        string passphrase)
    {
        if (string.IsNullOrWhiteSpace(passphrase) ||
            passphrase.Length < 16 ||
            passphrase.Length > 1024)
        {
            throw new ArgumentException(
                "Recovery passphrase must contain " +
                "between 16 and 1024 characters.",
                nameof(passphrase));
        }
    }

    private void EnsureSafeDirectory()
    {
        DirectoryInfo? current =
            new DirectoryInfo(_keyDirectory);

        while (current is not null)
        {
            if (current.Exists &&
                (current.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Recovery key storage cannot use " +
                    "symbolic links or junctions.");
            }

            current = current.Parent;
        }

        Directory.CreateDirectory(_keyDirectory);
    }

    private static void TryDelete(string path)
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