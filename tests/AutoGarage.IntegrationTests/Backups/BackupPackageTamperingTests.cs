using System.Buffers.Binary;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups;

[SupportedOSPlatform("windows")]
public sealed class BackupPackageTamperingTests
{
    private const int HeaderSize = 172;

    private const int RecordHeaderSize = 9;

    private const int TagSize = 16;

    private const int ChunkSize = 1024 * 1024;

    private const int FinalRecordSize = 25;

    private const int FullRecordSize =
        RecordHeaderSize + ChunkSize + TagSize;

    [Fact]
    public async Task P01_InvalidMagic_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await CreatePackageAsync(context);

        package[0] ^= 0xFF;

        await Assert.ThrowsAsync<InvalidDataException>(
            () => context.DecryptAsync(package));
    }

    [Fact]
    public async Task P02_UnsupportedVersion_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await CreatePackageAsync(context);

        BinaryPrimitives.WriteInt32BigEndian(
            package.AsSpan(8, 4),
            999);

        await Assert.ThrowsAsync<NotSupportedException>(
            () => context.DecryptAsync(package));
    }

    [Theory]
    [InlineData(12)]   // P03: Recovery envelope
    [InlineData(104)]  // P04: Wrapped backup key
    [InlineData(164)]  // P05: Nonce prefix
    [InlineData(181)]  // P06: First ciphertext byte
    [InlineData(1205)] // P07: First authentication tag
    public async Task P03_To_P07_ModifiedPackage_IsRejected(
        int offset)
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await CreatePackageAsync(context);

        package[offset] ^= 0xFF;

        await Assert.ThrowsAnyAsync<CryptographicException>(
            () => context.DecryptAsync(package));
    }

    [Fact]
    public async Task P08_ReorderedRecords_AreRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var original =
            BackupTestContext.CreateData(ChunkSize * 2);

        var package =
            await context.EncryptAsync(original);

        var firstRecord = package
            .AsSpan(HeaderSize, FullRecordSize)
            .ToArray();

        var secondRecord = package
            .AsSpan(
                HeaderSize + FullRecordSize,
                FullRecordSize)
            .ToArray();

        secondRecord.CopyTo(
            package,
            HeaderSize);

        firstRecord.CopyTo(
            package,
            HeaderSize + FullRecordSize);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => context.DecryptAsync(package));
    }

    [Fact]
    public async Task P09_MissingFinalRecord_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await CreatePackageAsync(context);

        var truncated =
            package[..^FinalRecordSize];

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => context.DecryptAsync(truncated));
    }

    [Fact]
    public async Task P10_TruncatedCiphertext_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await CreatePackageAsync(context);

        var truncated = package[
            ..(HeaderSize + RecordHeaderSize + 100)];

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => context.DecryptAsync(truncated));
    }

    [Fact]
    public async Task P11_TrailingData_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await CreatePackageAsync(context);

        var modified = new byte[package.Length + 1];

        package.CopyTo(modified, 0);

        modified[^1] = 0xFF;

        await Assert.ThrowsAsync<InvalidDataException>(
            () => context.DecryptAsync(modified));
    }

    [Fact]
    public async Task P12_InvalidRecordLength_IsRejected()
    {
        using var context = new BackupTestContext();

        await context.InitializeAsync();

        var package = await CreatePackageAsync(context);

        BinaryPrimitives.WriteInt32BigEndian(
            package.AsSpan(HeaderSize + 4, 4),
            int.MaxValue);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => context.DecryptAsync(package));
    }

    private static Task<byte[]> CreatePackageAsync(
        BackupTestContext context)
    {
        return context.EncryptAsync(
            BackupTestContext.CreateData(1024));
    }
}