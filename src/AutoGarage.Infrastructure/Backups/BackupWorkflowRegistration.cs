
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.Retention;
using AutoGarage.Infrastructure.Backups.Scheduling;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;

namespace AutoGarage.Infrastructure.Backups;

public static class BackupWorkflowRegistration
{
    public static IServiceCollection AddStagedBackupWorkflow(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<BackupPackageCreationService>();
        services.AddScoped<BackupRetentionSafetyInspector>();
        services.AddScoped<BackupRetentionMovePreflight>();
        services.AddScoped<BackupRetentionHandleBoundMove>();

        services.AddScoped<BackupRetentionJournal>(sp =>
        {
            var options = sp.GetRequiredService<
                Options.BackupStorageOptions>();

            var directory = Path.Combine(
                options.CatalogDirectory,
                "Retention");

            return new BackupRetentionJournal(directory);
        });

        services.AddScoped<BackupRetentionExecutor>();
        services.AddScoped<ScheduledRetention>();
        services.AddScoped<IBackupProtectionService, BackupProtectionService>();
        services.AddScoped<IBackupVerificationService, BackupVerificationService>();
        services.AddScoped<BackupRetentionRecoveryInspector>();
        services.AddScoped<BackupRetentionCatalogReader>();
        services.AddScoped<BackupRetentionQuarantinePaths>();
        services.AddScoped<BackupRetentionRollbackCoordinator>();
        services.AddScoped<IBackupScheduledRunRepository, BackupScheduledRunRepository>();
        services.AddScoped<BackupScheduledExecutionGuard>();
        services.AddScoped<BackupScheduledExecutionCoordinator>();
        services.AddScoped<BackupScheduledRecoveryInspector>();
        services.AddScoped<BackupScheduledJournalVerifier>();
        services.AddScoped<BackupScheduledRecoveryEvidenceInspector>();
        services.AddScoped<BackupScheduledPackageVerifier>();
        services.AddScoped<BackupScheduledFullRecoveryInspector>();
        services.AddHostedService<BackupSchedulerHostedService>();
        services.AddScoped<BackupCreationWorkflow>();

        services.AddScoped<BackupRestorePreflightService>();
        services.AddScoped<PostRestoreVerificationService>();
        services.AddScoped<BackupOfflineRestorePreparationService>();
        services.AddSingleton<OfflineRestoreJournal>();

        services.AddScoped<IBackupCreationWorkflow>(
            sp => sp.GetRequiredService<BackupCreationWorkflow>());

        services.AddScoped<SqlBackupRecoveryJournal>(sp =>
        {
            var paths = sp.GetRequiredService<
                SqlBackupPathValidator>();

            var connectionFactory = sp.GetRequiredService<
                SqlBackupConnectionFactory>();

            return SqlBackupProductionRecovery
                .Create(paths, connectionFactory)
                .Journal;
        });

        services.AddScoped<ISqlBackupTerminationGuard>(sp =>
            new SqlBackupTerminationGuard(
                sp.GetRequiredService<
                    SqlBackupConnectionFactory>(),
                sp.GetRequiredService<
                    Options.SqlServerBackupOptions>()));

        services.AddScoped<SqlBackupPackageFinalizer>(sp =>
            new SqlBackupPackageFinalizer(
                sp.GetRequiredService<
                    SqlBackupRecoveryJournal>(),
                sp.GetRequiredService<
                    ISqlBackupTerminationGuard>(),
                sp.GetRequiredService<
                    IBackupCatalogService>(),
                sp.GetRequiredService<
                    IBackupStorageService>(),
                sp.GetRequiredService<
                    IBackupEncryptionService>(),
                sp.GetRequiredService<
                    Security.BackupFileIntegrityService>(),
                sp.GetRequiredService<
                    SqlBackupPathValidator>(),
                sp.GetRequiredService<
                    Options.BackupStorageOptions>(),
                sp.GetRequiredService<SqlBackupConnectionFactory>()));
        return services;
    }


    public static void ValidateStagedBackupWorkflow(
        this IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        using var scope = services.CreateScope();


        _ = scope.ServiceProvider
            .GetRequiredService<IBackupCreationWorkflow>();
    }



    public static bool IsBackupEncryptionKeyInitialized(
        this IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        using var scope = services.CreateScope();

        var keyService = scope.ServiceProvider
            .GetRequiredService<BackupRecoveryKeyService>();

        return keyService.IsInitialized;
    }


    public static async Task ReconcileFinalizedBackupAsync(
        this IServiceProvider services,
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Backup recovery requires Windows.");
        }

        using var scope = services.CreateScope();

        var finalizer = scope.ServiceProvider
            .GetRequiredService<SqlBackupPackageFinalizer>();

        await finalizer.ReconcileFinalizedAsync(
            backupId,
            cancellationToken);
    }


    public static async Task ValidateProductionBackupConsistencyAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        cancellationToken.ThrowIfCancellationRequested();

        using var scope = services.CreateScope();

        var journal = scope.ServiceProvider
            .GetRequiredService<SqlBackupRecoveryJournal>();

        var catalog = scope.ServiceProvider
            .GetRequiredService<IBackupCatalogService>();

        var records = journal.Inspect();

        if (records.Any(x =>
            x.State is SqlBackupJournalState.Pending
                or SqlBackupJournalState.Completed
                or SqlBackupJournalState.Recovering
                or SqlBackupJournalState.Finalizing))
        {
            throw new InvalidOperationException(
                "Unresolved SQL backup journal state detected.");
        }

        var histories = await catalog.GetAllAsync(
            cancellationToken);

        var pending = histories.Where(x =>
            x.Status == BackupStatus.InProgress.ToString() ||
            x.FailureCode == "StagingFinalizationPending")
            .ToArray();

        if (pending.Length != 0)
        {
            throw new InvalidOperationException(
                "Incomplete backup catalog records detected: " +
                string.Join(", ",
                    pending.Select(x => x.BackupHistoryId)));
        }

        foreach (var record in records.Where(x =>
            x.State == SqlBackupJournalState.Finalized))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var backupName = record.BackupFileName;

            if (!string.Equals(
                    Path.GetExtension(backupName),
                    ".bak",
                    StringComparison.OrdinalIgnoreCase) ||
                !Guid.TryParseExact(
                    Path.GetFileNameWithoutExtension(backupName),
                    "N",
                    out var backupId))
            {
                throw new InvalidDataException(
                    "Invalid finalized backup identity.");
            }

            var history = await catalog.GetByIdAsync(
                backupId,
                cancellationToken);

            var expectedPackageName =
                $"{backupId:N}{Options.BackupStorageOptions.PackageExtension}";

            if (history is null ||
                history.IsDeleted ||
                history.BackupFileName != expectedPackageName ||
                history.Status != BackupStatus.Completed.ToString() ||
                !history.IsSuccessful ||
                !history.IsEncrypted ||
                !history.IsVerified ||
                !history.IncludesDatabase ||
                history.FailureCode is not null)
            {
                throw new InvalidOperationException(
                    "Finalized journal and catalog disagree: " +
                    backupId);
            }
        }
    }
}
