
using System.Security.Cryptography;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Retention;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Retention;

public sealed class BackupRetentionHandleBoundMoveTests
{
    [Fact]
    public void MoveVerified_PreservesFileIdentityAndContent()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var root = Path.Combine(
            Path.GetTempPath(),
            "AutoGarage-RetentionMoveTests",
            Guid.NewGuid().ToString("N"));

        var options = new BackupStorageOptions
        {
            RootDirectory = root
        };

        Directory.CreateDirectory(options.PackageDirectory);
        Directory.CreateDirectory(
            options.RetentionQuarantineDirectory);

        var backupId = Guid.NewGuid();

        var paths = new BackupRetentionQuarantinePaths(options);

        var sourcePath = paths.GetPackagePath(backupId);
        var destinationPath = paths.GetQuarantinePath(backupId);

        var originalBytes = RandomNumberGenerator.GetBytes(4096);
        File.WriteAllBytes(sourcePath, originalBytes);

        var preflight = new BackupRetentionMovePreflight(paths);
        var expectedIdentity = preflight.Verify(backupId);

        var mover = new BackupRetentionHandleBoundMove(paths);

        mover.MoveVerified(backupId, expectedIdentity);

        Assert.False(File.Exists(sourcePath));
        Assert.True(File.Exists(destinationPath));

        var actualBytes = File.ReadAllBytes(destinationPath);

        Assert.Equal(originalBytes, actualBytes);

        using var movedFile = new FileStream(
            destinationPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read);

        var actualIdentity =
            new SqlBackupWindowsFileIdentityReader()
                .Read(movedFile.SafeFileHandle);

        Assert.Equal(expectedIdentity, actualIdentity);

        movedFile.Dispose();

        Directory.Delete(root, recursive: true);
    }


    [Fact]
    public void MoveVerified_RejectsExistingDestination()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var root = Path.Combine(
            Path.GetTempPath(),
            "AutoGarage-RetentionMoveTests",
            Guid.NewGuid().ToString("N"));

        var options = new BackupStorageOptions
        {
            RootDirectory = root
        };

        Directory.CreateDirectory(options.PackageDirectory);
        Directory.CreateDirectory(
            options.RetentionQuarantineDirectory);

        var backupId = Guid.NewGuid();

        var paths = new BackupRetentionQuarantinePaths(options);

        var source = paths.GetPackagePath(backupId);
        var destination = paths.GetQuarantinePath(backupId);

        var sourceBytes = RandomNumberGenerator.GetBytes(1024);
        var existingBytes = RandomNumberGenerator.GetBytes(1024);

        File.WriteAllBytes(source, sourceBytes);

        var identity = new BackupRetentionMovePreflight(paths)
            .Verify(backupId);

        File.WriteAllBytes(destination, existingBytes);

        var mover = new BackupRetentionHandleBoundMove(paths);

        Assert.Throws<IOException>(() =>
            mover.MoveVerified(backupId, identity));

        Assert.Equal(sourceBytes, File.ReadAllBytes(source));
        Assert.Equal(existingBytes, File.ReadAllBytes(destination));

        Directory.Delete(root, recursive: true);
    }
}
