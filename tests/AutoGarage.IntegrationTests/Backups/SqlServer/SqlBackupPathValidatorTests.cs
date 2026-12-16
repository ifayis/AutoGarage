using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupPathValidatorTests
    : IDisposable
{
    private readonly BackupStorageOptions _options;

    private readonly SqlBackupPathValidator _validator;

    public SqlBackupPathValidatorTests()
    {
        _options = new BackupStorageOptions
        {
            RootDirectory = Path.Combine(
                Path.GetTempPath(),
                "AutoGarage.SqlBackupTests",
                Guid.NewGuid().ToString("N"))
        };

        Directory.CreateDirectory(
            _options.SqlStagingDirectory);

        _validator =
            new SqlBackupPathValidator(_options);
    }

    [Fact]
    public void SQL01_ValidBackupPath_IsGenerated()
    {
        var id = Guid.NewGuid();

        var path = _validator.CreateBackupPath(id);

        Assert.Equal(
            Path.Combine(
                _options.SqlStagingDirectory,
                $"{id:N}.bak"),
            path);

        Assert.Equal(
            path,
            _validator.ValidateForCreation(path));
    }

    [Fact]
    public void SQL02_EmptyBackupId_IsRejected()
    {
        Assert.Throws<ArgumentException>(() =>
            _validator.CreateBackupPath(Guid.Empty));
    }

    [Fact]
    public void SQL03_RelativePath_IsRejected()
    {
        Assert.Throws<ArgumentException>(() =>
            _validator.ValidateForCreation(
                $"{Guid.NewGuid():N}.bak"));
    }

    [Fact]
    public void SQL04_PathOutsideStaging_IsRejected()
    {
        var path = Path.Combine(
            _options.RootDirectory,
            $"{Guid.NewGuid():N}.bak");

        Assert.Throws<InvalidOperationException>(() =>
            _validator.ValidateForCreation(path));
    }

    [Fact]
    public void SQL05_InvalidExtension_IsRejected()
    {
        var path = Path.Combine(
            _options.SqlStagingDirectory,
            $"{Guid.NewGuid():N}.txt");

        Assert.Throws<InvalidOperationException>(() =>
            _validator.ValidateForCreation(path));
    }

    [Fact]
    public void SQL06_InvalidFilename_IsRejected()
    {
        var path = Path.Combine(
            _options.SqlStagingDirectory,
            "invalid-name.bak");

        Assert.Throws<InvalidOperationException>(() =>
            _validator.ValidateForCreation(path));
    }

    [Fact]
    public void SQL07_NetworkPath_IsRejected()
    {
        var path =
            $@"\\RemoteServer\Backups\{Guid.NewGuid():N}.bak";

        Assert.Throws<InvalidOperationException>(() =>
            _validator.ValidateForCreation(path));
    }

    [Fact]
    public void SQL08_AlternateDataStream_IsRejected()
    {
        var path =
            _validator.CreateBackupPath(Guid.NewGuid()) +
            ":hidden";

        Assert.Throws<InvalidOperationException>(() =>
            _validator.ValidateForCreation(path));
    }

    [Fact]
    public void SQL09_SymbolicLinkFile_IsRejected()
    {
        var target = Path.Combine(
            _options.RootDirectory,
            "actual.bak");

        File.WriteAllBytes(
            target,
            new byte[] { 1, 2, 3 });

        var link = _validator.CreateBackupPath(
            Guid.NewGuid());

        File.CreateSymbolicLink(link, target);

        try
        {
            Assert.Throws<IOException>(() =>
                _validator.ValidateExisting(link));

            Assert.Throws<IOException>(() =>
                _validator.ValidateForCleanup(link));
        }
        finally
        {
            File.Delete(link);
        }

        Assert.True(File.Exists(target));
    }

    [Fact]
    public async Task SQL10_DirectoryJunction_IsRejected()
    {
        var staging =
            _options.SqlStagingDirectory;

        Directory.Delete(staging);

        var target = Path.Combine(
            _options.RootDirectory,
            "ActualStaging");

        Directory.CreateDirectory(target);

        var startInfo =
            new System.Diagnostics.ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments =
                    $"/d /c mklink /J \"{staging}\" \"{target}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

        using var process =
            System.Diagnostics.Process.Start(startInfo)
            ?? throw new InvalidOperationException(
                "Unable to start junction creation.");

        var outputTask =
            process.StandardOutput.ReadToEndAsync();

        var errorTask =
            process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        var output = await outputTask;

        var error = await errorTask;

        try
        {
            Assert.True(
                process.ExitCode == 0,
                output + Environment.NewLine + error);

            var path = _validator.CreateBackupPath(
                Guid.NewGuid());

            Assert.Throws<IOException>(() =>
                _validator.ValidateForCreation(path));

            Assert.Throws<IOException>(() =>
                _validator.ValidateForCleanup(path));
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(
                    staging,
                    recursive: false);
            }
        }

        Assert.True(Directory.Exists(target));
    }

    [Fact]
    public void SQL11_ExistingDestination_IsRejected()
    {
        var path = _validator.CreateBackupPath(
            Guid.NewGuid());

        File.WriteAllBytes(
            path,
            new byte[] { 10, 20, 30 });

        Assert.Throws<IOException>(() =>
            _validator.ValidateForCreation(path));
    }

    [Fact]
    public void SQL12_EmptyBackupFile_IsRejected()
    {
        var path = _validator.CreateBackupPath(
            Guid.NewGuid());

        File.WriteAllBytes(
            path,
            Array.Empty<byte>());

        Assert.Throws<InvalidDataException>(() =>
            _validator.ValidateExisting(path));
    }

    [Fact]
    public void SQL29_MissingStagingDirectory_IsRejected()
    {
        Directory.Delete(
            _options.SqlStagingDirectory);

        var path = _validator.CreateBackupPath(
            Guid.NewGuid());

        Assert.Throws<DirectoryNotFoundException>(() =>
            _validator.ValidateForCreation(path));
    }

    [Fact]
    public void SQL30_EmptyFile_IsAcceptedForCleanup()
    {
        var path = _validator.CreateBackupPath(
            Guid.NewGuid());

        File.WriteAllBytes(
            path,
            Array.Empty<byte>());

        Assert.Equal(
            path,
            _validator.ValidateForCleanup(path));
    }

    [Fact]
    public void SQL31_PathTraversalOutsideStaging_IsRejected()
    {
        var path = Path.Combine(
            _options.SqlStagingDirectory,
            "..",
            $"{Guid.NewGuid():N}.bak");

        Assert.Throws<InvalidOperationException>(() =>
            _validator.ValidateForCreation(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(_options.RootDirectory))
        {
            Directory.Delete(
                _options.RootDirectory,
                recursive: true);
        }
    }
}