
using System;
using System.IO;
using System.Threading.Tasks;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlStagingRecoveryInspectorTests
{
    private static string NewTestDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "AutoGarage-C76-" +
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(path);

        return path;
    }

    [Fact]
    public void SQL133_EmptyStaging_IsAccepted()
    {
        var directory = NewTestDirectory();

        try
        {
            var inspector =
                new SqlStagingRecoveryInspector(directory);

            var result = inspector.Inspect();

            Assert.True(result.IsEmpty);
            Assert.False(result.RequiresRecovery);

            inspector.RequireEmptyStaging();
        }
        finally
        {
            Directory.Delete(directory);
        }
    }

    [Fact]
    public async Task SQL134_PlaintextBackup_IsPreservedAndBlocked()
    {
        var directory = NewTestDirectory();

        var backupPath = Path.Combine(
            directory,
            Guid.NewGuid().ToString("N") + ".bak");

        try
        {
            var original = new byte[]
            {
                10, 20, 30, 40, 50
            };

            await File.WriteAllBytesAsync(
                backupPath,
                original);

            var inspector =
                new SqlStagingRecoveryInspector(directory);

            var result = inspector.Inspect();

            Assert.True(result.RequiresRecovery);
            Assert.Single(result.Entries);

            Assert.Equal(
                SqlStagingEntryKind.CandidateBackup,
                result.Entries[0].Kind);

            Assert.Equal(
                original.Length,
                result.Entries[0].SizeBytes);

            Assert.Throws<InvalidOperationException>(
                inspector.RequireEmptyStaging);

            Assert.Equal(
                original,
                await File.ReadAllBytesAsync(backupPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task SQL135_UnexpectedFile_IsNotDeleted()
    {
        var directory = NewTestDirectory();

        var filePath = Path.Combine(
            directory,
            "unexpected.tmp");

        try
        {
            await File.WriteAllTextAsync(
                filePath,
                "preserve this file");

            var inspector =
                new SqlStagingRecoveryInspector(directory);

            var result = inspector.Inspect();

            Assert.True(result.RequiresRecovery);

            Assert.Equal(
                SqlStagingEntryKind.UnexpectedFile,
                Assert.Single(result.Entries).Kind);

            Assert.Throws<InvalidOperationException>(
                inspector.RequireEmptyStaging);

            Assert.Equal(
                "preserve this file",
                await File.ReadAllTextAsync(filePath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SQL136_MissingDirectory_FailsClosed()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "AutoGarage-C76-Missing-" +
            Guid.NewGuid().ToString("N"));

        var inspector =
            new SqlStagingRecoveryInspector(directory);

        Assert.Throws<DirectoryNotFoundException>(
            inspector.Inspect);
    }

    [Fact]
    public void SQL137_Subdirectory_IsReported()
    {
        var directory = NewTestDirectory();

        try
        {
            Directory.CreateDirectory(
                Path.Combine(directory, "unexpected"));

            var inspector =
                new SqlStagingRecoveryInspector(directory);

            var result = inspector.Inspect();

            Assert.True(result.RequiresRecovery);

            Assert.Equal(
                SqlStagingEntryKind.Directory,
                Assert.Single(result.Entries).Kind);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
