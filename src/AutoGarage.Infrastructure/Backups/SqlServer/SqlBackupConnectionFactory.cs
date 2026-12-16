using AutoGarage.Infrastructure.Backups.Options;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

public sealed class SqlBackupConnectionFactory
{
    private readonly string _connectionString;

    public string DatabaseName { get; }

    public SqlBackupConnectionFactory(
        IConfiguration configuration,
        SqlServerBackupOptions options)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(options);

        options.Validate();

        var connectionString =
            configuration.GetConnectionString("AutoGarageDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "The AutoGarageDb connection string is missing.");
        }

        var builder =
            new SqlConnectionStringBuilder(connectionString);

        DatabaseName = builder.InitialCatalog;

        ValidateDatabaseName(DatabaseName);

        ValidateLocalServer(builder.DataSource);

        if (!string.IsNullOrWhiteSpace(builder.AttachDBFilename))
        {
            throw new InvalidOperationException(
                "Attached database files are not supported.");
        }

        if (builder.UserInstance)
        {
            throw new InvalidOperationException(
                "SQL Server user instances are not supported.");
        }

        builder.InitialCatalog = "master";

        builder.ConnectTimeout =
            options.ConnectionTimeoutSeconds;

        builder.Pooling = false;

        builder.Enlist = false;

        builder.ConnectRetryCount = 0;

        builder.MultipleActiveResultSets = false;

        builder.ApplicationIntent =
            ApplicationIntent.ReadWrite;

        builder.ApplicationName =
            "AutoGarage.BackupEngine";

        _connectionString = builder.ConnectionString;
    }

    public async Task<SqlConnection> OpenAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var connection =
            new SqlConnection(_connectionString);

        try
        {
            await connection.OpenAsync(cancellationToken);

            return connection;
        }
        catch
        {
            await connection.DisposeAsync();

            throw;
        }
    }

    private static void ValidateDatabaseName(string databaseName)
    {
        if (string.IsNullOrWhiteSpace(databaseName) ||
            databaseName.Length > 128)
        {
            throw new InvalidOperationException(
                "A valid target database name is required.");
        }

        string[] systemDatabases =
        {
            "master",
            "model",
            "msdb",
            "tempdb",
            "mssqlsystemresource"
        };

        if (systemDatabases.Contains(
                databaseName,
                StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "System database backups are not permitted.");
        }
    }

    private static void ValidateLocalServer(string dataSource)
    {
        var server = dataSource.Trim();

        var instanceSeparator = server.IndexOf('\\');

        var host = instanceSeparator >= 0
            ? server[..instanceSeparator]
            : server;

        string[] allowedHosts =
        {
            ".",
            "(local)",
            "localhost",
            Environment.MachineName
        };

        if (!allowedHosts.Contains(
                host,
                StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The SQL backup engine requires a local SQL Server instance.");
        }
    }
}