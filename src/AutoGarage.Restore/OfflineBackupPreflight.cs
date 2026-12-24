
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.Storage;
using AutoGarage.Infrastructure.Data;
using AutoGarage.Infrastructure.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AutoGarage.Restore;

internal static class OfflineBackupPreflight
{
    public static async Task VerifyAsync(
        IConfiguration configuration,
        BackupStorageOptions storageOptions,
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
            throw new ArgumentException(
                "A valid backup ID is required.",
                nameof(backupId));

        var configuredConnectionString =
            configuration.GetConnectionString("AutoGarageDb");

        if (string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            throw new InvalidOperationException(
                "AutoGarage database connection is missing.");
        }

        var connectionString = new SqlConnectionStringBuilder(
            configuredConnectionString)
        {
            Pooling = false
        }.ConnectionString;

        var services = new ServiceCollection();

        services.AddSingleton(storageOptions);

        services.AddDbContext<AutoGarageDbContext>(
            options => options.UseSqlServer(connectionString));

        services.AddScoped<
            IBackupHistoryRepository,
            BackupHistoryRepository>();

        services.AddScoped<
            IBackupCatalogService,
            BackupCatalogService>();

        services.AddSingleton<
            IBackupStorageService,
            BackupStorageService>();

        services.AddSingleton<BackupKeyProtectionService>();
        services.AddSingleton<BackupRecoveryKeyService>();

        services.AddSingleton<
            IBackupEncryptionService,
            BackupEncryptionService>();

        services.AddSingleton<BackupFileIntegrityService>();

        services.AddScoped<BackupRestorePreflightService>();

        using var provider = services.BuildServiceProvider(
            validateScopes: true);

        using var scope = provider.CreateScope();

        var preflight = scope.ServiceProvider
            .GetRequiredService<BackupRestorePreflightService>();

        await preflight.ValidateAsync(
            backupId,
            new RestoreBackupRequest
            {
                ConfirmRestore = true,
                RecoveryPassphrase = null
            },
            cancellationToken);
    }
}
