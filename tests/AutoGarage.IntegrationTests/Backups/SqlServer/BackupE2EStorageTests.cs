
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class BackupE2EStorageTests
{
    [Fact]
    public void TestStorage_IsIsolatedAndInitiallyEmpty()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var setup = new BackupE2ETestStorage();

        Assert.StartsWith(
            @"C:\AutoGarage-BackupE2E-Test\",
            setup.Options.RootDirectory,
            StringComparison.OrdinalIgnoreCase);

        Assert.Empty(
            Directory.GetFiles(
                setup.Options.SqlStagingDirectory));

        Assert.Empty(
            Directory.GetFiles(
                setup.Options.PackageDirectory));

        Assert.False(setup.Keys.IsInitialized);

        Assert.Empty(setup.Journal.Inspect());

        setup.Gate.RequireSafeToStart();
    }
}
