using System.Security.Cryptography;

namespace AutoGarage.Infrastructure.Backups.Security;

public sealed class BackupFileIntegrityService
{
    public async Task<string> ComputeSha256Async(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (!stream.CanRead)
        {
            throw new ArgumentException(
                "The stream must be readable.",
                nameof(stream));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var hash = await SHA256.HashDataAsync(
            stream,
            cancellationToken);

        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public async Task<string> ComputeFileSha256Async(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            1024 * 1024,
            FileOptions.Asynchronous |
            FileOptions.SequentialScan);

        return await ComputeSha256Async(
            stream,
            cancellationToken);
    }

    public async Task<bool> VerifySha256Async(
        Stream stream,
        string expectedChecksum,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (string.IsNullOrWhiteSpace(expectedChecksum) ||
            expectedChecksum.Length != 64)
        {
            return false;
        }

        byte[] expectedHash;

        try
        {
            expectedHash =
                Convert.FromHexString(expectedChecksum);
        }
        catch (FormatException)
        {
            return false;
        }

        var actualChecksum = await ComputeSha256Async(
            stream,
            cancellationToken);

        var actualHash =
            Convert.FromHexString(actualChecksum);

        return CryptographicOperations.FixedTimeEquals(
            actualHash,
            expectedHash);
    }
}