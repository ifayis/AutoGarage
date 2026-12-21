
using System.Security.Cryptography;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Retention;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Retention;

public sealed class BackupRetentionRollbackMoveTests
{
    [Fact]
    public void MoveBackVerified_RestoresOriginalFile()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var root = CreateTestRoot();

        var options = new BackupStorageOptions
        {
            RootDirectory = root
        };

        Directory.CreateDirectory(options.PackageDirectory);
        Directory.CreateDirectory(
            options.RetentionQuarantineDirectory);

        var id = Guid.NewGuid();
        var paths = new BackupRetentionQuarantinePaths(options);

        var primaryPath = paths.GetPackagePath(id);
        var quarantinePath = paths.GetQuarantinePath(id);

        var originalBytes =
            RandomNumberGenerator.GetBytes(4096);

        File.WriteAllBytes(quarantinePath, originalBytes);

        var identity = ReadIdentity(quarantinePath);

        var mover = new BackupRetentionHandleBoundMove(paths);

        // Test the rollback primitive using an isolated file.
        mover.MoveBackVerified(id, identity);

        Assert.True(File.Exists(primaryPath));
        Assert.False(File.Exists(quarantinePath));
        Assert.Equal(
            originalBytes,
            File.ReadAllBytes(primaryPath));
        Assert.Equal(identity, ReadIdentity(primaryPath));

        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void MoveBackVerified_RejectsOccupiedDestination()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var root = CreateTestRoot();

        var options = new BackupStorageOptions
        {
            RootDirectory = root
        };

        Directory.CreateDirectory(options.PackageDirectory);
        Directory.CreateDirectory(
            options.RetentionQuarantineDirectory);

        var id = Guid.NewGuid();
        var paths = new BackupRetentionQuarantinePaths(options);

        var primaryPath = paths.GetPackagePath(id);
        var quarantinePath = paths.GetQuarantinePath(id);

        var quarantinedBytes =
            RandomNumberGenerator.GetBytes(1024);

        var existingBytes =
            RandomNumberGenerator.GetBytes(1024);

        File.WriteAllBytes(
            quarantinePath,
            quarantinedBytes);

        var identity = ReadIdentity(quarantinePath);

        File.WriteAllBytes(primaryPath, existingBytes);

        var mover = new BackupRetentionHandleBoundMove(paths);

        Assert.Throws<IOException>(() =>
            mover.MoveBackVerified(id, identity));

        Assert.Equal(
            quarantinedBytes,
            File.ReadAllBytes(quarantinePath));

        Assert.Equal(
            existingBytes,
            File.ReadAllBytes(primaryPath));

        Directory.Delete(root, recursive: true);
    }

    private static string CreateTestRoot()
    {
        return Path.Combine(
            Path.GetTempPath(),
            "AutoGarage-RetentionRollbackTests",
            Guid.NewGuid().ToString("N"));
    }

    private static SqlBackupWindowsFileIdentity ReadIdentity(
        string path)
    {
        using var file = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read);

        return new SqlBackupWindowsFileIdentityReader()
            .Read(file.SafeFileHandle);
    }
}
