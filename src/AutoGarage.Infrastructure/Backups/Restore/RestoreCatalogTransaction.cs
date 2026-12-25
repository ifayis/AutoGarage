using System.Data;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AutoGarage.Infrastructure.Backups.Restore;

internal static class RestoreCatalogTransaction
{
    internal static async Task<RestoreCatalogAction> ExecuteAsync(
        IServiceScopeFactory scopeFactory,
        OfflineRestoreJournal journal,
        OfflineRestoreRecord expectedRecord,
        RestoreCatalogSnapshot expectedSnapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(journal);
        ArgumentNullException.ThrowIfNull(expectedRecord);
        ArgumentNullException.ThrowIfNull(expectedSnapshot);

        RequireIsolatedExecution();

        cancellationToken.ThrowIfCancellationRequested();

        if (expectedRecord.OperationId == Guid.Empty ||
            expectedRecord.State != "Executing" ||
            expectedRecord.LastCheckpoint != "StagingCleaned" ||
            expectedRecord.FailureStage is not null ||
            expectedRecord.FailedAtUtc.HasValue ||
            expectedRecord.RecoveryBackupId is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            expectedRecord.SelectedBackupSetGuid
                is not Guid selectedBackupSetGuid ||
            selectedBackupSetGuid == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Restore operation is not ready for " +
                "catalog reconciliation.");
        }

        if (journal.Inspect() != expectedRecord)
        {
            throw new InvalidOperationException(
                "Restore journal changed before reconciliation.");
        }

        await using var scope = scopeFactory.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<AutoGarageDbContext>();

        var factory = scope.ServiceProvider
            .GetRequiredService<SqlBackupConnectionFactory>();

        var databaseName = factory.DatabaseName;

        if (databaseName is not (
                "AutoGarage_BackupTests" or
                "AutoGarage_RestoreTests") ||
            databaseName != expectedRecord.TargetDatabase)
        {
            throw new InvalidOperationException(
                "Production catalog reconciliation is disabled.");
        }

        if (context.ChangeTracker.Entries().Any())
        {
            throw new InvalidOperationException(
                "A clean catalog context is required.");
        }

        var connection = context.Database.GetDbConnection()
            as SqlConnection
            ?? throw new InvalidOperationException(
                "SQL Server connection is required.");

        if (connection.Database != databaseName)
        {
            throw new InvalidOperationException(
                "Unexpected catalog database configuration.");
        }

        await context.Database.OpenConnectionAsync(
            cancellationToken);

        try
        {
            if (connection.Database != databaseName)
            {
                throw new InvalidOperationException(
                    "Unexpected connected catalog database.");
            }

            var verifiedServerName =
                await factory.VerifyServerIdentityAsync(
                    connection,
                    cancellationToken);

            var snapshot =
                RestoreCatalogSnapshotStore.ReadVerified(
                    expectedRecord.OperationId,
                    verifiedServerName,
                    databaseName,
                    expectedRecord.BackupHistoryId,
                    recoveryId,
                    selectedBackupSetGuid);

            if (snapshot != expectedSnapshot)
            {
                throw new InvalidDataException(
                    "Protected catalog snapshot changed " +
                    "before reconciliation.");
            }

            if (journal.Inspect() != expectedRecord)
            {
                throw new InvalidOperationException(
                    "Restore journal changed before transaction.");
            }

            await using var transaction =
                await context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            try
            {
                var selectedId = expectedRecord.BackupHistoryId;

                var histories = await context.BackupHistories
                    .IgnoreQueryFilters()
                    .AsTracking()
                    .Where(x =>
                        x.BackupHistoryId == selectedId ||
                        x.BackupHistoryId == recoveryId)
                    .OrderBy(x => x.BackupHistoryId)
                    .ToListAsync(cancellationToken);

                var selected = histories.SingleOrDefault(
                    x => x.BackupHistoryId == selectedId);

                var recovery = histories.SingleOrDefault(
                    x => x.BackupHistoryId == recoveryId);

                var plan = RestoreCatalogReconciliationPlan.Create(
                    expectedRecord,
                    snapshot,
                    selected,
                    recovery,
                    verifiedServerName,
                    databaseName);

                if (plan.OperationId != expectedRecord.OperationId ||
                    plan.SelectedBackupId != selectedId ||
                    plan.RecoveryBackupId != recoveryId)
                {
                    throw new InvalidDataException(
                        "Catalog reconciliation plan identity mismatch.");
                }

                if (plan.Action ==
                    RestoreCatalogAction.CompleteSelectedAndInsertRecovery)
                {
                    if (selected is null ||
                        recovery is not null ||
                        snapshot.Selected is null ||
                        snapshot.Recovery is null)
                    {
                        throw new InvalidDataException(
                            "Unexpected catalog state before writing.");
                    }

                    RequireIsolatedExecution();

                    if (journal.Inspect() != expectedRecord)
                    {
                        throw new InvalidOperationException(
                            "Restore journal changed before writing.");
                    }

                    CompleteSelectedHistory(
                        selected,
                        snapshot.Selected);

                    var recoveryHistory =
                        CreateRecoveryHistory(snapshot.Recovery);

                    context.BackupHistories.Add(recoveryHistory);

                    context.ChangeTracker.DetectChanges();

                    var changes = context.ChangeTracker.Entries()
                        .Where(x =>
                            x.State == EntityState.Added ||
                            x.State == EntityState.Modified ||
                            x.State == EntityState.Deleted)
                        .ToArray();

                    if (changes.Length != 2 ||
                        !changes.Any(x =>
                            x.State == EntityState.Modified &&
                            ReferenceEquals(x.Entity, selected)) ||
                        !changes.Any(x =>
                            x.State == EntityState.Added &&
                            ReferenceEquals(
                                x.Entity,
                                recoveryHistory)))
                    {
                        throw new InvalidOperationException(
                            "Unexpected catalog changes detected.");
                    }

                    cancellationToken.ThrowIfCancellationRequested();

                    var affectedEntries =
                        await context.SaveChangesAsync(
                            cancellationToken);

                    if (affectedEntries != 2)
                    {
                        throw new InvalidOperationException(
                            "Unexpected catalog save count.");
                    }
                }
                else if (plan.Action != RestoreCatalogAction.None)
                {
                    throw new InvalidOperationException(
                        "Unsupported reconciliation action.");
                }

                var persisted = await context.BackupHistories
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(x =>
                        x.BackupHistoryId == selectedId ||
                        x.BackupHistoryId == recoveryId)
                    .ToListAsync(cancellationToken);

                if (persisted.Count != 2)
                {
                    throw new InvalidDataException(
                        "Reconciled catalog records are incomplete.");
                }

                var persistedSelected = persisted.Single(
                    x => x.BackupHistoryId == selectedId);

                var persistedRecovery = persisted.Single(
                    x => x.BackupHistoryId == recoveryId);

                var verificationPlan =
                    RestoreCatalogReconciliationPlan.Create(
                        expectedRecord,
                        snapshot,
                        persistedSelected,
                        persistedRecovery,
                        verifiedServerName,
                        databaseName);

                if (verificationPlan.Action !=
                    RestoreCatalogAction.None)
                {
                    throw new InvalidDataException(
                        "Persisted catalog verification failed.");
                }

                var finalSnapshot =
                    RestoreCatalogSnapshotStore.ReadVerified(
                        expectedRecord.OperationId,
                        verifiedServerName,
                        databaseName,
                        selectedId,
                        recoveryId,
                        selectedBackupSetGuid);

                if (finalSnapshot != snapshot)
                {
                    throw new InvalidDataException(
                        "Protected snapshot changed during transaction.");
                }

                RequireIsolatedExecution();

                if (journal.Inspect() != expectedRecord ||
                    connection.Database != databaseName)
                {
                    throw new InvalidOperationException(
                        "Restore evidence changed before commit.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                await transaction.CommitAsync(
                    CancellationToken.None);

                return plan.Action;
            }
            catch (Exception transactionException)
            {
                try
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);
                }
                catch (Exception rollbackException)
                {
                    throw new AggregateException(
                        "Catalog transaction failed and rollback " +
                        "could not be confirmed. Review is required.",
                        transactionException,
                        rollbackException);
                }

                throw;
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private static void CompleteSelectedHistory(
        BackupHistory history,
        RestoreCatalogEntry entry)
    {
        if (history.BackupHistoryId != entry.BackupHistoryId ||
            history.BackupFileName != entry.BackupFileName ||
            history.BackupType != entry.BackupType ||
            history.BackupStartedAt != entry.BackupStartedAt ||
            history.Status != BackupStatus.InProgress.ToString() ||
            history.IsDeleted ||
            history.IsSuccessful ||
            !entry.IsProtected)
        {
            throw new InvalidDataException(
                "Selected catalog history cannot be completed.");
        }

        ApplyCompletedMetadata(history, entry);
    }

    private static BackupHistory CreateRecoveryHistory(
        RestoreCatalogEntry entry)
    {
        if (entry.BackupHistoryId == Guid.Empty ||
            entry.BackupType != BackupType.PreRestore.ToString() ||
            !entry.IsProtected)
        {
            throw new InvalidDataException(
                "Invalid recovery history metadata.");
        }

        var history = new BackupHistory
        {
            BackupHistoryId = entry.BackupHistoryId,
            BackupFileName = entry.BackupFileName,
            BackupType = entry.BackupType,
            BackupStartedAt = entry.BackupStartedAt,
            CreatedBy = entry.CreatedBy,

            IncludesDatabase = true,
            IncludesApplicationFiles = false,

            IsDeleted = false,
            IsExternalCopyCreated = false
        };

        ApplyCompletedMetadata(history, entry);

        return history;
    }

    private static void ApplyCompletedMetadata(
        BackupHistory history,
        RestoreCatalogEntry entry)
    {
        if (history.BackupHistoryId != entry.BackupHistoryId ||
            !entry.IsProtected ||
            entry.FileSizeBytes <= 0 ||
            string.IsNullOrWhiteSpace(entry.Sha256Checksum) ||
            entry.Sha256Checksum.Length != 64 ||
            !entry.Sha256Checksum.All(Uri.IsHexDigit))
        {
            throw new InvalidDataException(
                "Invalid completed backup metadata.");
        }

        history.Status = BackupStatus.Completed.ToString();

        history.IsSuccessful = true;
        history.IsEncrypted = true;
        history.IsVerified = true;
        history.IsProtected = true;

        history.BackupCompletedAt = entry.BackupCompletedAt;
        history.FileSizeBytes = entry.FileSizeBytes;
        history.Sha256Checksum = entry.Sha256Checksum;
        history.PackageFormatVersion = entry.PackageFormatVersion;

        history.ApplicationVersion = entry.ApplicationVersion;
        history.DatabaseName = entry.DatabaseName;
        history.SqlServerVersion = entry.SqlServerVersion;
        history.LatestMigration = entry.LatestMigration;

        history.EncryptionKeyId = entry.EncryptionKeyId;

        history.VerifiedAt = entry.VerifiedAt;
        history.VerifiedBy = entry.VerifiedBy;

        history.IsMonthlyRecoveryPoint =
            entry.IsMonthlyRecoveryPoint;

        history.RetainUntilUtc = entry.RetainUntilUtc;

        history.UpdatedAt = entry.UpdatedAt;
        history.UpdatedBy = entry.UpdatedBy;
    }

    private static void RequireIsolatedExecution()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Catalog reconciliation requires Windows.");
        }

        var environment =
            Environment.GetEnvironmentVariable(
                "ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable(
                "DOTNET_ENVIRONMENT");

        if (environment != "Development" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") != "1" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1")
        {
            throw new InvalidOperationException(
                "Catalog reconciliation requires an isolated " +
                "offline Development environment.");
        }
    }
}