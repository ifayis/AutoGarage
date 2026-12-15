using System.Buffers.Binary;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups.Format;

namespace AutoGarage.Infrastructure.Backups.Security;

[SupportedOSPlatform("windows")]
public sealed class BackupEncryptionService
    : IBackupEncryptionService
{
    private readonly BackupRecoveryKeyService _recovery;

    private static readonly byte[] KeyWrapContext =
        "AutoGarage.BackupDataKey.v1"u8.ToArray();

    public BackupEncryptionService(
        BackupRecoveryKeyService recovery)
    {
        ArgumentNullException.ThrowIfNull(recovery);

        _recovery = recovery;
    }

    public async Task EncryptAsync(
        Stream plaintext,
        Stream encryptedPackage,
        CancellationToken cancellationToken = default)
    {
        ValidateStreams(
            plaintext,
            encryptedPackage);

        cancellationToken.ThrowIfCancellationRequested();

        var (masterKey, recoveryEnvelope) =
            await _recovery.LoadLocalKeyAsync(
                cancellationToken);

        var dataKey =
            RandomNumberGenerator.GetBytes(
                BackupPackageFormat.KeySize);

        var plaintextBuffer =
            new byte[BackupPackageFormat.ChunkSize];

        var ciphertextBuffer =
            new byte[BackupPackageFormat.ChunkSize];

        try
        {
            var noncePrefix =
                RandomNumberGenerator.GetBytes(
                    BackupPackageFormat.NoncePrefixSize);

            var wrappedKey = WrapDataKey(
                masterKey,
                dataKey);

            var packageHeader = CreatePackageHeader(
                recoveryEnvelope,
                wrappedKey,
                noncePrefix);

            await encryptedPackage.WriteAsync(
                packageHeader,
                cancellationToken);

            using var aes = new AesGcm(
                dataKey,
                BackupPackageFormat.TagSize);

            uint index = 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var bytesRead =
                    await ReadChunkAsync(
                        plaintext,
                        plaintextBuffer,
                        cancellationToken);

                if (bytesRead == 0)
                {
                    break;
                }

                if (index == uint.MaxValue)
                {
                    throw new InvalidDataException(
                        "Backup exceeds package format limits.");
                }

                var recordHeader =
                    BackupPackageFormat.CreateRecordHeader(
                        index,
                        bytesRead,
                        BackupPackageFormat.DataRecord);

                var nonce =
                    BackupPackageFormat.CreateNonce(
                        noncePrefix,
                        index);

                var associatedData =
                    BackupPackageFormat.CreateAssociatedData(
                        packageHeader,
                        recordHeader);

                var tag =
                    new byte[BackupPackageFormat.TagSize];

                aes.Encrypt(
                    nonce,
                    plaintextBuffer.AsSpan(0, bytesRead),
                    ciphertextBuffer.AsSpan(0, bytesRead),
                    tag,
                    associatedData);

                await encryptedPackage.WriteAsync(
                    recordHeader,
                    cancellationToken);

                await encryptedPackage.WriteAsync(
                    ciphertextBuffer.AsMemory(0, bytesRead),
                    cancellationToken);

                await encryptedPackage.WriteAsync(
                    tag,
                    cancellationToken);

                index++;
            }

            var finalHeader =
                BackupPackageFormat.CreateRecordHeader(
                    index,
                    0,
                    BackupPackageFormat.FinalRecord);

            var finalNonce =
                BackupPackageFormat.CreateNonce(
                    noncePrefix,
                    index);

            var finalAssociatedData =
                BackupPackageFormat.CreateAssociatedData(
                    packageHeader,
                    finalHeader);

            var finalTag =
                new byte[BackupPackageFormat.TagSize];

            aes.Encrypt(
                finalNonce,
                Array.Empty<byte>(),
                Array.Empty<byte>(),
                finalTag,
                finalAssociatedData);

            await encryptedPackage.WriteAsync(
                finalHeader,
                cancellationToken);

            await encryptedPackage.WriteAsync(
                finalTag,
                cancellationToken);

            await encryptedPackage.FlushAsync(
                cancellationToken);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(masterKey);

            CryptographicOperations.ZeroMemory(dataKey);

            CryptographicOperations.ZeroMemory(
                plaintextBuffer);

            CryptographicOperations.ZeroMemory(
                ciphertextBuffer);
        }
    }

    public async Task DecryptAsync(
        Stream encryptedPackage,
        Stream plaintext,
        string? recoveryPassphrase,
        CancellationToken cancellationToken = default)
    {
        ValidateStreams(
            encryptedPackage,
            plaintext);

        cancellationToken.ThrowIfCancellationRequested();

        var packageHeader =
            new byte[BackupPackageFormat.HeaderSize];

        await encryptedPackage.ReadExactlyAsync(
            packageHeader,
            cancellationToken);

        ValidatePackageHeader(packageHeader);

        var recoveryEnvelope = packageHeader
            .AsSpan(
                12,
                BackupPackageFormat.RecoveryEnvelopeSize)
            .ToArray();

        var wrappedKeyOffset =
            12 + BackupPackageFormat.RecoveryEnvelopeSize;

        var wrappedKey = packageHeader
            .AsSpan(
                wrappedKeyOffset,
                BackupPackageFormat.WrappedKeySize)
            .ToArray();

        var noncePrefix = packageHeader
            .AsSpan(
                wrappedKeyOffset +
                BackupPackageFormat.WrappedKeySize,
                BackupPackageFormat.NoncePrefixSize)
            .ToArray();

        byte[]? masterKey = null;

        byte[]? dataKey = null;

        var ciphertextBuffer =
            new byte[BackupPackageFormat.ChunkSize];

        var plaintextBuffer =
            new byte[BackupPackageFormat.ChunkSize];

        try
        {
            if (recoveryPassphrase is not null)
            {
                masterKey =
                    BackupRecoveryKeyService.RecoverMasterKey(
                        recoveryEnvelope,
                        recoveryPassphrase);
            }
            else
            {
                var local =
                    await _recovery.LoadLocalKeyAsync(
                        cancellationToken);

                masterKey = local.MasterKey;
            }

            dataKey = UnwrapDataKey(
                masterKey,
                wrappedKey);

            using var aes = new AesGcm(
                dataKey,
                BackupPackageFormat.TagSize);

            uint expectedIndex = 0;

            var recordHeader =
                new byte[BackupPackageFormat.RecordHeaderSize];

            var tag =
                new byte[BackupPackageFormat.TagSize];

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                await encryptedPackage.ReadExactlyAsync(
                    recordHeader,
                    cancellationToken);

                var index =
                    BinaryPrimitives.ReadUInt32BigEndian(
                        recordHeader.AsSpan(0, 4));

                var length =
                    BinaryPrimitives.ReadInt32BigEndian(
                        recordHeader.AsSpan(4, 4));

                var recordType = recordHeader[8];

                if (index != expectedIndex)
                {
                    throw new InvalidDataException(
                        "Invalid backup record sequence.");
                }

                var nonce =
                    BackupPackageFormat.CreateNonce(
                        noncePrefix,
                        index);

                var associatedData =
                    BackupPackageFormat.CreateAssociatedData(
                        packageHeader,
                        recordHeader);

                if (recordType ==
                    BackupPackageFormat.FinalRecord)
                {
                    if (length != 0)
                    {
                        throw new InvalidDataException(
                            "Invalid final backup record.");
                    }

                    await encryptedPackage.ReadExactlyAsync(
                        tag,
                        cancellationToken);

                    aes.Decrypt(
                        nonce,
                        Array.Empty<byte>(),
                        tag,
                        Array.Empty<byte>(),
                        associatedData);

                    var trailingByte = new byte[1];

                    var trailingCount =
                        await encryptedPackage.ReadAsync(
                            trailingByte.AsMemory(),
                            cancellationToken);

                    if (trailingCount != 0)
                    {
                        throw new InvalidDataException(
                            "Unexpected data after final record.");
                    }

                    await plaintext.FlushAsync(
                        cancellationToken);

                    return;
                }

                if (recordType !=
                    BackupPackageFormat.DataRecord ||
                    length <= 0 ||
                    length > BackupPackageFormat.ChunkSize ||
                    expectedIndex == uint.MaxValue)
                {
                    throw new InvalidDataException(
                        "Invalid encrypted backup record.");
                }

                await encryptedPackage.ReadExactlyAsync(
                    ciphertextBuffer.AsMemory(0, length),
                    cancellationToken);

                await encryptedPackage.ReadExactlyAsync(
                    tag,
                    cancellationToken);

                aes.Decrypt(
                    nonce,
                    ciphertextBuffer.AsSpan(0, length),
                    tag,
                    plaintextBuffer.AsSpan(0, length),
                    associatedData);

                await plaintext.WriteAsync(
                    plaintextBuffer.AsMemory(0, length),
                    cancellationToken);

                expectedIndex++;
            }
        }
        finally
        {
            if (masterKey is not null)
            {
                CryptographicOperations.ZeroMemory(
                    masterKey);
            }

            if (dataKey is not null)
            {
                CryptographicOperations.ZeroMemory(
                    dataKey);
            }

            CryptographicOperations.ZeroMemory(
                plaintextBuffer);

            CryptographicOperations.ZeroMemory(
                ciphertextBuffer);
        }
    }

    private static byte[] WrapDataKey(
        byte[] masterKey,
        byte[] dataKey)
    {
        var nonce =
            RandomNumberGenerator.GetBytes(
                BackupPackageFormat.NonceSize);

        var ciphertext =
            new byte[BackupPackageFormat.KeySize];

        var tag =
            new byte[BackupPackageFormat.TagSize];

        using var aes = new AesGcm(
            masterKey,
            BackupPackageFormat.TagSize);

        aes.Encrypt(
            nonce,
            dataKey,
            ciphertext,
            tag,
            KeyWrapContext);

        var result =
            new byte[BackupPackageFormat.WrappedKeySize];

        nonce.CopyTo(result, 0);

        ciphertext.CopyTo(
            result,
            BackupPackageFormat.NonceSize);

        tag.CopyTo(
            result,
            BackupPackageFormat.NonceSize +
            BackupPackageFormat.KeySize);

        return result;
    }

    private static byte[] UnwrapDataKey(
        byte[] masterKey,
        byte[] wrappedKey)
    {
        if (wrappedKey.Length !=
            BackupPackageFormat.WrappedKeySize)
        {
            throw new InvalidDataException(
                "Invalid wrapped backup key.");
        }

        var nonce = wrappedKey.AsSpan(
            0,
            BackupPackageFormat.NonceSize);

        var ciphertext = wrappedKey.AsSpan(
            BackupPackageFormat.NonceSize,
            BackupPackageFormat.KeySize);

        var tag = wrappedKey.AsSpan(
            BackupPackageFormat.NonceSize +
            BackupPackageFormat.KeySize,
            BackupPackageFormat.TagSize);

        var dataKey =
            new byte[BackupPackageFormat.KeySize];

        try
        {
            using var aes = new AesGcm(
                masterKey,
                BackupPackageFormat.TagSize);

            aes.Decrypt(
                nonce,
                ciphertext,
                tag,
                dataKey,
                KeyWrapContext);

            return dataKey;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(
                dataKey);

            throw;
        }
    }

    private static byte[] CreatePackageHeader(
        byte[] recoveryEnvelope,
        byte[] wrappedKey,
        byte[] noncePrefix)
    {
        var header =
            new byte[BackupPackageFormat.HeaderSize];

        BackupPackageFormat.Magic.CopyTo(header);

        BinaryPrimitives.WriteInt32BigEndian(
            header.AsSpan(8, 4),
            BackupPackageFormat.Version);

        var offset = 12;

        recoveryEnvelope.CopyTo(header, offset);
        offset += recoveryEnvelope.Length;

        wrappedKey.CopyTo(header, offset);
        offset += wrappedKey.Length;

        noncePrefix.CopyTo(header, offset);

        return header;
    }

    private static void ValidatePackageHeader(
        byte[] header)
    {
        if (!header.AsSpan(0, 8).SequenceEqual(
                BackupPackageFormat.Magic))
        {
            throw new InvalidDataException(
                "Not a valid AutoGarage backup package.");
        }

        var version =
            BinaryPrimitives.ReadInt32BigEndian(
                header.AsSpan(8, 4));

        if (version != BackupPackageFormat.Version)
        {
            throw new NotSupportedException(
                "Unsupported backup package version.");
        }
    }

    private static async Task<int> ReadChunkAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var totalRead = 0;

        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(
                buffer.AsMemory(
                    totalRead,
                    buffer.Length - totalRead),
                cancellationToken);

            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        return totalRead;
    }

    private static void ValidateStreams(
        Stream source,
        Stream destination)
    {
        ArgumentNullException.ThrowIfNull(source);

        ArgumentNullException.ThrowIfNull(destination);

        if (ReferenceEquals(source, destination))
        {
            throw new ArgumentException(
                "Source and destination streams must differ.");
        }

        if (!source.CanRead)
        {
            throw new ArgumentException(
                "Source stream must be readable.");
        }

        if (!destination.CanWrite)
        {
            throw new ArgumentException(
                "Destination stream must be writable.");
        }
    }
}