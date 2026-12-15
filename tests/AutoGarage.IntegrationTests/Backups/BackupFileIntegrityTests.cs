using System.Runtime.Versioning;
using System.Text;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups;

[SupportedOSPlatform("windows")]
public sealed class BackupFileIntegrityTests
{
    [Fact]
    public async Task H01_KnownSha256Vector_IsCorrect()
    {
        using var context = new BackupTestContext();

        using var source = new MemoryStream(
            Encoding.UTF8.GetBytes("abc"));

        var checksum =
            await context.Integrity.ComputeSha256Async(
                source);

        const string expected =
            "ba7816bf8f01cfea414140de5dae2223" +
            "b00361a396177a9cb410ff61f20015ad";

        Assert.Equal(expected, checksum);
    }

    [Fact]
    public async Task H02_IdenticalData_MatchesChecksum()
    {
        using var context = new BackupTestContext();

        var data = BackupTestContext.CreateData(1024);

        using var first = new MemoryStream(data);

        var checksum =
            await context.Integrity.ComputeSha256Async(
                first);

        using var second = new MemoryStream(data);

        var result =
            await context.Integrity.VerifySha256Async(
                second,
                checksum);

        Assert.True(result);
    }

    [Fact]
    public async Task H03_ModifiedData_FailsVerification()
    {
        using var context = new BackupTestContext();

        var data = BackupTestContext.CreateData(1024);

        using var original = new MemoryStream(data);

        var checksum =
            await context.Integrity.ComputeSha256Async(
                original);

        data[0] ^= 0xFF;

        using var modified = new MemoryStream(data);

        var result =
            await context.Integrity.VerifySha256Async(
                modified,
                checksum);

        Assert.False(result);
    }

    [Fact]
    public async Task H04_InvalidChecksumFormat_IsRejected()
    {
        using var context = new BackupTestContext();

        using var source = new MemoryStream(
            BackupTestContext.CreateData(100));

        var invalidLength =
            await context.Integrity.VerifySha256Async(
                source,
                "invalid-checksum");

        var invalidHex =
            await context.Integrity.VerifySha256Async(
                source,
                new string('Z', 64));

        Assert.False(invalidLength);
        Assert.False(invalidHex);
    }

    [Fact]
    public async Task H05_FileAndStreamHashes_AreIdentical()
    {
        using var context = new BackupTestContext();

        var data = BackupTestContext.CreateData(4096);

        var path = Path.Combine(
            context.RootDirectory,
            "integrity-test.bin");

        await File.WriteAllBytesAsync(path, data);

        using var source = new MemoryStream(data);

        var streamChecksum =
            await context.Integrity.ComputeSha256Async(
                source);

        var fileChecksum =
            await context.Integrity.ComputeFileSha256Async(
                path);

        Assert.Equal(streamChecksum, fileChecksum);
    }

    [Fact]
    public async Task H06_CancelledChecksum_IsRejected()
    {
        using var context = new BackupTestContext();

        using var source = new MemoryStream(
            BackupTestContext.CreateData(1024));

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => context.Integrity.ComputeSha256Async(
                source,
                cancellation.Token));
    }
}