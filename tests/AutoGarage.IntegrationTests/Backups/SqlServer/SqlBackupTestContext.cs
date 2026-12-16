using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

internal sealed class SqlBackupTestContext : IAsyncDisposable
{
    public const string TestDatabaseName =
        "AutoGarage_BackupTests";

    public const string TestConnectionString =
        @"Server=localhost\SQLEXPRESS;" +
        "Database=AutoGarage_BackupTests;" +
        "Integrated Security=True;" +
        "TrustServerCertificate=True;";

    private readonly HashSet<string> _ownedPaths =
        new(StringComparer.OrdinalIgnoreCase);

    public BackupStorageOptions StorageOptions { get; }

    public SqlServerBackupOptions SqlOptions { get; }

    public SqlBackupPathValidator PathValidator { get; }

    public SqlBackupConnectionFactory ConnectionFactory { get; }

    public SqlServerBackupService Service { get; }

    public SqlBackupFileCleanup Cleanup { get; }

    public SqlBackupTestContext()
    {
        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_RUN_SQL_BACKUP_TESTS") != "1")
        {
            throw new InvalidOperationException(
                "SQL backup integration tests require explicit opt-in.");
        }

        var connectionBuilder =
            new SqlConnectionStringBuilder(
                TestConnectionString);

        if (!string.Equals(
                connectionBuilder.InitialCatalog,
                TestDatabaseName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "SQL backup tests must use the dedicated test database.");
        }

        if (!string.Equals(
                connectionBuilder.DataSource,
                @"localhost\SQLEXPRESS",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Unexpected SQL Server test instance.");
        }

        StorageOptions = new BackupStorageOptions
        {
            RootDirectory =
                @"C:\ProgramData\AutoGarage\BackupStorage"
        };

        SqlOptions = new SqlServerBackupOptions
        {
            BackupCommandTimeoutSeconds = 120,
            VerificationCommandTimeoutSeconds = 120,
            ConnectionTimeoutSeconds = 15
        };

        if (!Directory.Exists(
                StorageOptions.SqlStagingDirectory))
        {
            throw new DirectoryNotFoundException(
                "SQL backup staging directory is missing.");
        }

        PathValidator =
            new SqlBackupPathValidator(StorageOptions);

        ConnectionFactory =
            new SqlBackupConnectionFactory(
                CreateConfiguration(TestConnectionString),
                SqlOptions);

        Service = new SqlServerBackupService(
            ConnectionFactory,
            PathValidator,
            SqlOptions);

        Cleanup = new SqlBackupFileCleanup(
            PathValidator);
    }

    public static IConfiguration CreateConfiguration(
        string? connectionString)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:AutoGarageDb"] =
                        connectionString
                })
            .Build();
    }

    public string NewBackupPath()
    {
        var path = PathValidator.CreateBackupPath(
            Guid.NewGuid());

        PathValidator.ValidateForCreation(path);

        _ownedPaths.Add(path);

        return path;
    }

    public async Task EnsureTestDatabaseAsync()
    {
        await using var connection =
            new SqlConnection(TestConnectionString);

        await connection.OpenAsync();

        await using var command =
            connection.CreateCommand();

        command.CommandText = """
            SELECT DB_NAME();
            """;

        var databaseName =
            Convert.ToString(
                await command.ExecuteScalarAsync());

        Assert.Equal(
            TestDatabaseName,
            databaseName);

        command.CommandText = """
            SELECT COUNT(*)
            FROM dbo.BackupTestRecords;
            """;

        var recordCount =
            Convert.ToInt32(
                await command.ExecuteScalarAsync());

        Assert.Equal(3, recordCount);

        command.CommandText = """
            SELECT SUM(Amount)
            FROM dbo.BackupTestRecords;
            """;

        var total = Convert.ToDecimal(
            await command.ExecuteScalarAsync());

        Assert.Equal(426.500m, total);
    }

    public async ValueTask DisposeAsync()
    {
        var errors = new List<Exception>();

        foreach (var path in _ownedPaths)
        {
            try
            {
                await Cleanup.DeleteAsync(path);
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        }

        if (errors.Count > 0)
        {
            throw new AggregateException(
                "SQL backup test cleanup failed.",
                errors);
        }
    }
}

[CollectionDefinition(
    "SqlServerBackup",
    DisableParallelization = true)]
public sealed class SqlServerBackupCollection
{
}