using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupConnectionFactoryTests
{
    [Fact]
    public void SQL13_MissingConnectionString_IsRejected()
    {
        var configuration =
            SqlBackupTestContext.CreateConfiguration(null);

        Assert.Throws<InvalidOperationException>(() =>
            new SqlBackupConnectionFactory(
                configuration,
                new SqlServerBackupOptions()));
    }

    [Theory]
    [InlineData("master")]
    [InlineData("model")]
    [InlineData("msdb")]
    [InlineData("tempdb")]
    [InlineData("mssqlsystemresource")]
    public void SQL14_SystemDatabase_IsRejected(
        string databaseName)
    {
        var configuration =
            SqlBackupTestContext.CreateConfiguration(
                $@"Server=localhost\SQLEXPRESS;" +
                $"Database={databaseName};" +
                "Integrated Security=True;");

        Assert.Throws<InvalidOperationException>(() =>
            new SqlBackupConnectionFactory(
                configuration,
                new SqlServerBackupOptions()));
    }

    [Fact]
    public void SQL15_RemoteSqlServer_IsRejected()
    {
        var configuration =
            SqlBackupTestContext.CreateConfiguration(
                @"Server=RemoteServer\SQLEXPRESS;" +
                "Database=AutoGarage_BackupTests;" +
                "Integrated Security=True;");

        Assert.Throws<InvalidOperationException>(() =>
            new SqlBackupConnectionFactory(
                configuration,
                new SqlServerBackupOptions()));
    }

    [Fact]
    public void SQL32_ValidConnection_PreservesTargetDatabase()
    {
        var configuration =
            SqlBackupTestContext.CreateConfiguration(
                SqlBackupTestContext.TestConnectionString);

        var factory =
            new SqlBackupConnectionFactory(
                configuration,
                new SqlServerBackupOptions());

        Assert.Equal(
            SqlBackupTestContext.TestDatabaseName,
            factory.DatabaseName);
    }

    [Fact]
    public void SQL33_MissingDatabaseName_IsRejected()
    {
        var configuration =
            SqlBackupTestContext.CreateConfiguration(
                @"Server=localhost\SQLEXPRESS;" +
                "Integrated Security=True;");

        Assert.Throws<InvalidOperationException>(() =>
            new SqlBackupConnectionFactory(
                configuration,
                new SqlServerBackupOptions()));
    }

    [Fact]
    public void SQL34_AttachedDatabaseFile_IsRejected()
    {
        var configuration =
            SqlBackupTestContext.CreateConfiguration(
                @"Server=localhost\SQLEXPRESS;" +
                "Database=AutoGarage_BackupTests;" +
                @"AttachDbFilename=C:\Test\Database.mdf;" +
                "Integrated Security=True;");

        Assert.Throws<InvalidOperationException>(() =>
            new SqlBackupConnectionFactory(
                configuration,
                new SqlServerBackupOptions()));
    }

    [Theory]
    [InlineData(0, 900, 30)]
    [InlineData(1800, 0, 30)]
    [InlineData(1800, 900, 0)]
    [InlineData(86401, 900, 30)]
    [InlineData(1800, 86401, 30)]
    [InlineData(1800, 900, 121)]
    public void SQL35_InvalidTimeout_IsRejected(
        int backupTimeout,
        int verificationTimeout,
        int connectionTimeout)
    {
        var options = new SqlServerBackupOptions
        {
            BackupCommandTimeoutSeconds =
                backupTimeout,

            VerificationCommandTimeoutSeconds =
                verificationTimeout,

            ConnectionTimeoutSeconds =
                connectionTimeout
        };

        Assert.Throws<ArgumentOutOfRangeException>(
            options.Validate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(301)]
    public void SQL108_InvalidTerminationTimeout_IsRejected(
    int timeout)
    {
        var options =
            new SqlServerBackupOptions
            {
                TerminationVerificationTimeoutSeconds =
                    timeout
            };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => options.Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    [InlineData(5001)]
    public void SQL109_InvalidTerminationPollingInterval_IsRejected(
    int interval)
    {
        var options =
            new SqlServerBackupOptions
            {
                TerminationPollingIntervalMilliseconds =
                    interval
            };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => options.Validate());
    }

    [Fact]
    public void SQL110_PollingIntervalMustBeShorterThanTimeout()
    {
        var options =
            new SqlServerBackupOptions
            {
                TerminationVerificationTimeoutSeconds = 5,

                TerminationPollingIntervalMilliseconds = 5000
            };

        Assert.Throws<ArgumentException>(
            () => options.Validate());
    }
}