
using System;
using System.IO;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupSecureFileInspectorTests
{
    private sealed class Context : IDisposable
    {
        public string Root { get; }
        public string Staging { get; }
        public string BackupPath { get; }

        public SqlBackupSecureFileInspector Inspector { get; }

        public Context()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage-C76B62-" +
                Guid.NewGuid().ToString("N"));

            Staging = Path.Combine(Root, "SqlStaging");

            Directory.CreateDirectory(Staging);

            BackupPath = Path.Combine(
                Staging,
                Guid.NewGuid().ToString("N") + ".bak");

            File.WriteAllBytes(
                BackupPath,
                new byte[] { 10, 20, 30, 40 });

            Inspector = new SqlBackupSecureFileInspector(
                Staging);
        }

        public void Dispose()
        {
            // Only this isolated test directory.
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }

    [Fact]
    public void SQL170_ValidFile_ReturnsStableIdentity()
    {
        using var context = new Context();

        var first = context.Inspector.Inspect(
            context.BackupPath);

        var second = context.Inspector.Inspect(
            context.BackupPath);

        Assert.Equal(
            first.VolumeSerialNumber,
            second.VolumeSerialNumber);

        Assert.Equal(first.FileIndex, second.FileIndex);

        Assert.Equal(4L, first.SizeBytes);

        context.Inspector.RequireSameIdentity(
            context.BackupPath, first);
    }

    [Fact]
    public void SQL171_OutsideStaging_IsRejected()
    {
        using var context = new Context();

        var outside = Path.Combine(
            context.Root,
            Guid.NewGuid().ToString("N") + ".bak");

        File.WriteAllBytes(outside, new byte[] { 1, 2 });

        Assert.Throws<InvalidDataException>(() =>
            context.Inspector.Inspect(outside));

        Assert.True(File.Exists(outside));
    }

    [Fact]
    public void SQL172_ReplacedFile_IsDetected()
    {
        using var context = new Context();

        var previous = context.Inspector.Inspect(
            context.BackupPath);

        // Keep the original file alive under another name,
        // preventing its file index from being reused.
        var oldPath = Path.Combine(
            context.Staging, "previous-test-file.tmp");

        File.Move(context.BackupPath, oldPath);

        File.WriteAllBytes(
            context.BackupPath,
            new byte[] { 5, 6, 7, 8 });

        Assert.Throws<InvalidOperationException>(() =>
            context.Inspector.RequireSameIdentity(
                context.BackupPath,
                previous));

        Assert.True(File.Exists(oldPath));
        Assert.True(File.Exists(context.BackupPath));
    }

    [Fact]
    public void SQL173_InvalidFileName_IsRejected()
    {
        using var context = new Context();

        var invalid = Path.Combine(
            context.Staging,
            "manual-backup.bak");

        File.WriteAllBytes(
            invalid,
            new byte[] { 1, 2, 3 });

        Assert.Throws<InvalidDataException>(() =>
            context.Inspector.Inspect(invalid));

        Assert.True(File.Exists(invalid));
    }

    [Fact]
    public void SQL174_MissingFile_FailsClosed()
    {
        using var context = new Context();

        var missing = Path.Combine(
            context.Staging,
            Guid.NewGuid().ToString("N") + ".bak");

        Assert.Throws<FileNotFoundException>(() =>
            context.Inspector.Inspect(missing));
    }
}
