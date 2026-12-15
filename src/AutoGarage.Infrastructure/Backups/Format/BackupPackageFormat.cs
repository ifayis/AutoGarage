using System.Buffers.Binary;
using System.Text;

namespace AutoGarage.Infrastructure.Backups.Format;

internal static class BackupPackageFormat
{
    public static ReadOnlySpan<byte> Magic =>
        "AGBACKUP"u8;

    public const int Version = 1;

    public const int KeySize = 32;

    public const int SaltSize = 32;

    public const int NonceSize = 12;

    public const int TagSize = 16;

    public const int ChunkSize = 1024 * 1024;

    public const int Pbkdf2Iterations = 600_000;

    public const int NoncePrefixSize = 8;

    public const int RecoveryEnvelopeSize =
        SaltSize + NonceSize + KeySize + TagSize;

    public const int WrappedKeySize =
        NonceSize + KeySize + TagSize;

    public const int HeaderSize =
        8 + 4 + RecoveryEnvelopeSize +
        WrappedKeySize + NoncePrefixSize;

    public const int RecordHeaderSize = 9;

    public const byte DataRecord = 0;

    public const byte FinalRecord = 1;

    public static byte[] CreateNonce(
        ReadOnlySpan<byte> prefix,
        uint index)
    {
        if (prefix.Length != NoncePrefixSize)
        {
            throw new ArgumentException(
                "Invalid nonce prefix.");
        }

        var nonce = new byte[NonceSize];

        prefix.CopyTo(nonce);

        BinaryPrimitives.WriteUInt32BigEndian(
            nonce.AsSpan(NoncePrefixSize),
            index);

        return nonce;
    }

    public static byte[] CreateRecordHeader(
        uint index,
        int length,
        byte recordType)
    {
        var header = new byte[RecordHeaderSize];

        BinaryPrimitives.WriteUInt32BigEndian(
            header.AsSpan(0, 4),
            index);

        BinaryPrimitives.WriteInt32BigEndian(
            header.AsSpan(4, 4),
            length);

        header[8] = recordType;

        return header;
    }

    public static byte[] CreateAssociatedData(
        byte[] packageHeader,
        byte[] recordHeader)
    {
        var result = new byte[
            packageHeader.Length +
            recordHeader.Length];

        Buffer.BlockCopy(
            packageHeader,
            0,
            result,
            0,
            packageHeader.Length);

        Buffer.BlockCopy(
            recordHeader,
            0,
            result,
            packageHeader.Length,
            recordHeader.Length);

        return result;
    }
}