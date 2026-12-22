
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Infrastructure.Backups.Storage;
using AutoGarage.Infrastructure.Data;
using AutoGarage.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AutoGarage.Restore;

internal static class OfflineRestoreServices
{
    public static ServiceProvider Create(
        IConfiguration configuration,
        BackupStorageOptions storageOptions)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(storageOptions);

        var connectionString =
            configuration.GetConnectionString("AutoGarageDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "AutoGarageDb connection string is missing.");
        }

        var sqlOptions = configuration
            .GetSection(SqlServerBackupOptions.SectionName)
            .Get<SqlServerBackupOptions>()
            ?? new SqlServerBackupOptions();

        sqlOptions.Validate();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddOptions();

        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(storageOptions);
        services.AddSingleton(sqlOptions);

        services.AddDbContext<AutoGarageDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<
            IBackupHistoryRepository,
            BackupHistoryRepository>();

        services.AddScoped<
            IBackupCatalogService,
            BackupCatalogService>();

        services.AddSingleton<SqlBackupPathValidator>();
        services.AddSingleton<SqlBackupConnectionFactory>();

        services.AddScoped<
            ISqlServerBackupService,
            SqlServerBackupService>();

        services.AddSingleton<
            IBackupStorageService,
            BackupStorageService>();

        services.AddSingleton<BackupKeyProtectionService>();
        services.AddSingleton<BackupRecoveryKeyService>();

        services.AddSingleton<
            IBackupEncryptionService,
            BackupEncryptionService>();

        services.AddSingleton<BackupFileIntegrityService>();

        services.AddStagedBackupWorkflow();

        return services.BuildServiceProvider(
            validateScopes: true);
    }
}
