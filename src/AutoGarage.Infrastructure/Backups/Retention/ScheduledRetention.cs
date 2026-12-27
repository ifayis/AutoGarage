using System.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.Scheduling;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AutoGarage.Infrastructure.Backups.Retention;

// No public endpoint. Called once, only after TryCompleteAsync succeeded.
internal sealed class ScheduledRetention(
    AutoGarageDbContext db, BackupStorageOptions storage,
    SqlBackupConnectionFactory factory, SqlBackupPathValidator paths,
    OfflineRestoreJournal restores, BackupRetentionJournal journal,
    BackupRetentionExecutor gate, BackupRetentionSafetyInspector safety,
    BackupScheduledPackageVerifier verifier, BackupRetentionMovePreflight preflight,
    BackupRetentionQuarantinePaths locations, BackupRetentionHandleBoundMove mover, IBackupRetentionPreviewService preview,
    IBackupSettingsRepository settings, ILogger<ScheduledRetention> log)
{
    internal static DateTime OmanMonthStartUtc(DateTime utc)
    {
        var local = DateTime.SpecifyKind(utc, DateTimeKind.Utc).AddHours(4);
        return new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(-4);
    }

    internal static bool CanRotate(BackupHistory row, BackupHistory fresh, string database, DateTime now) =>
        row.BackupHistoryId != Guid.Empty && row.BackupHistoryId != fresh.BackupHistoryId &&
        row.DatabaseName == database && row.BackupType == BackupType.Automatic.ToString() &&
        row.BackupCompletedAt.HasValue && row.BackupCompletedAt < fresh.BackupCompletedAt &&
        row.Status == BackupStatus.Completed.ToString() && row.IsVerified && row.IsSuccessful &&
        row.IsEncrypted && row.IncludesDatabase && !row.IncludesApplicationFiles &&
        !row.IsDeleted && !row.IsProtected && row.FailureCode == null &&
        (row.RetainUntilUtc == null || row.RetainUntilUtc <= now) &&
        row.BackupFileName == $"{row.BackupHistoryId:N}.agbackup" &&
        row.FileSizeBytes > 0 && row.Sha256Checksum is { Length: 64 } &&
        row.Sha256Checksum.All(Uri.IsHexDigit);

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal async Task RunAsync(Guid runId, Guid id, BackupSchedulerOptions options, CancellationToken ct)
    {
        var database = factory.DatabaseName;
        Require(options.Enabled && (options.RetentionMode is "Preview" or "Apply") &&
            options.RetentionDatabase == database &&
            (database is "AutoGarageDb" or "AutoGarage_RestoreTests"), "Check retention mode and target.");
        var test = database == "AutoGarage_RestoreTests";
        Require(test == (Environment.GetEnvironmentVariable("AUTOGARAGE_ISOLATED_RESTORE_TEST") == "1"),
            "Incorrect isolation mode.");
        var root = test ? @"C:\AutoGarage-RestoreTestStorage" :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "AutoGarage", "BackupStorage");
        Require(string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(storage.RootDirectory)),
            root, StringComparison.OrdinalIgnoreCase), "Storage target mismatch.");
        using var lease = await SqlBackupCrossProcessLock.AcquireAsync(ct);
        _ = locations.GetQuarantinePath(id);
        _ = locations.GetPackagePath(id);
        var recovery = SqlBackupProductionRecovery.Create(paths, factory);
        var records = recovery.Journal.Inspect();
        Require(records.All(x => x.State is SqlBackupJournalState.Finalized or SqlBackupJournalState.Resolved),
            "Pending SQL journal.");
        SqlBackupJournalRecord Finalized(Guid key)
        {
            var entry = records.Single(x => x.BackupFileName.Equals($"{key:N}.bak", StringComparison.OrdinalIgnoreCase));
            Require(entry.State == SqlBackupJournalState.Finalized && entry.DatabaseName == database,
                "SQL backup identity mismatch.");
            return entry;
        }
        Finalized(id);
        Require(restores.Inspect() == null && !restores.IsRecoveryBackupReferenced(id), "Restore evidence present.");
        Require(await gate.GetRetentionBlockReasonUnderLockAsync(ct) == null, "Unresolved retention journal.");
        Require(!Directory.EnumerateFileSystemEntries(storage.RetentionQuarantineDirectory).Any(), "Quarantine occupied.");

        await db.Database.OpenConnectionAsync(ct);
        var connection = db.Database.GetDbConnection();
        Require(connection.Database == database && connection is Microsoft.Data.SqlClient.SqlConnection,
            "Catalog connection mismatch.");
        await factory.VerifyServerIdentityAsync((Microsoft.Data.SqlClient.SqlConnection)connection, ct);
        BackupHistory? confirmed = null;
        var started = false;
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            Require(!started, "Retention must not replay after a failure.");
            started = true;
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var policy = await settings.GetAsync(ct);
            Require(policy is { IsAutomaticBackupEnabled: true, TimeZone: "Asia/Muscat" }, "Scheduling disabled or time zone changed.");
            var runs = db.BackupScheduledRuns.AsNoTracking();
            Require(!await runs.AnyAsync(x => x.Status == "Running", ct), "Another scheduled run is active.");
            var complete = runs.Where(x => x.Status == "Completed" && x.CompletedAtUtc != null &&
                x.IntendedBackupHistoryId == x.BackupHistoryId && x.FailureCode == null);
            Require(await complete.AnyAsync(x => x.BackupScheduledRunId == runId && x.BackupHistoryId == id, ct),
                "Missing completed scheduled run.");
            var rows = db.BackupHistories.AsNoTracking().Where(x => !x.IsDeleted);
            Require(!await rows.AnyAsync(x => x.Status == "InProgress" || x.FailureCode == "StagingFinalizationPending", ct),
                "Unfinished backup blocks retention.");
            var fresh = await rows.SingleAsync(x => x.BackupHistoryId == id, ct);
            Require(fresh.DatabaseName == database && fresh.BackupCompletedAt.HasValue &&
                fresh.BackupCompletedAt <= DateTime.UtcNow && fresh.IsProtected && !fresh.IncludesApplicationFiles &&
                fresh.RetainUntilUtc == null && !fresh.IsMonthlyRecoveryPoint, "Unexpected new backup metadata.");
            var check = await verifier.InspectAsync(id, ct);
            Require(check.PackageVerified && check.CatalogValid, "New package verification failed.");
            confirmed = fresh;
            var start = OmanMonthStartUtc(fresh.BackupCompletedAt!.Value);
            var end = start.AddMonths(1);
            var monthly = !await rows.AnyAsync(x => x.IsMonthlyRecoveryPoint && x.DatabaseName == database &&
                x.BackupType == "Automatic" && x.Status == "Completed" && x.IsVerified && x.IsSuccessful &&
                x.BackupCompletedAt >= start && x.BackupCompletedAt < end, ct);
            var plan = await preview.GetPreviewAsync(ct);
            var candidates = plan.Where(x => x.Decision == "PotentialCandidate").Select(x => x.BackupHistoryId).ToArray();
            var old = await rows.Where(x => x.BackupType == "Automatic" && !x.IsProtected &&
                x.DatabaseName == database && x.BackupCompletedAt < fresh.BackupCompletedAt &&
                complete.Any(r => r.BackupHistoryId == x.BackupHistoryId))
                .OrderBy(x => x.BackupCompletedAt).ThenBy(x => x.BackupHistoryId).ToListAsync(ct);
            var eligible = old.Where(x => candidates.Contains(x.BackupHistoryId) &&
                CanRotate(x, fresh, database, DateTime.UtcNow)).Take(2).ToArray();
            log.LogInformation("Retention {Mode} for {Id}. Monthly selection {Monthly}. Up to two candidates {Ids}",
                options.RetentionMode, id, monthly, string.Join(",", eligible.Select(x => x.BackupHistoryId)));
            if (options.RetentionMode == "Preview") return;
            // Only this invocation's brand-new run can enter the managed pool.
            // The preview independently protects the newest verified point.
            Require(await rows.Where(x => x.BackupHistoryId == id && x.IsProtected)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsProtected, false)
                    .SetProperty(x => x.IsMonthlyRecoveryPoint, monthly), ct) == 1, "Enrollment conflict.");
            await tx.CommitAsync(ct);
        });

        // Re-evaluate after each commit under the same cross-process lock.
        if (options.RetentionMode != "Apply") return;
        var anchor = confirmed ?? throw new InvalidOperationException("Missing fresh package.");
        for (int pass = 0; pass < 2; pass++)
        {
            var entered = false;
            var moved = false;
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                Require(!entered, "Do not replay a retention operation.");
                entered = true;
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var rows = db.BackupHistories.AsNoTracking().Where(x => !x.IsDeleted);
                var fresh = await rows.SingleAsync(x => x.BackupHistoryId == id, ct);
                Require(fresh.DatabaseName == database && fresh.IsVerified && fresh.IsSuccessful &&
                    fresh.Status == "Completed" && fresh.IsEncrypted && fresh.IncludesDatabase, "New backup changed.");
                Require(fresh.Sha256Checksum == anchor.Sha256Checksum && fresh.FileSizeBytes == anchor.FileSizeBytes &&
                    fresh.BackupCompletedAt == anchor.BackupCompletedAt && fresh.BackupType == "Automatic",
                    "New package metadata changed.");
                var plan = await preview.GetPreviewAsync(ct);
                var candidates = plan.Where(x => x.Decision == "PotentialCandidate").Select(x => x.BackupHistoryId).ToHashSet();
                var old = await rows.Where(x => x.BackupType == "Automatic" && !x.IsProtected &&
                    x.DatabaseName == database && x.BackupCompletedAt < fresh.BackupCompletedAt &&
                    db.BackupScheduledRuns.Any(r => r.Status == "Completed" && r.CompletedAtUtc != null &&
                        r.FailureCode == null && r.IntendedBackupHistoryId == x.BackupHistoryId && r.BackupHistoryId == x.BackupHistoryId))
                    .OrderBy(x => x.BackupCompletedAt).ThenBy(x => x.BackupHistoryId).ToListAsync(ct);
                var victim = old.FirstOrDefault(x => candidates.Contains(x.BackupHistoryId) && CanRotate(x, fresh, database, DateTime.UtcNow));
                if (victim == null) return;
                var key = victim.BackupHistoryId;
                var sql = Finalized(key);
                // Hold the new recovery point open against replacement through disposal of the old one.
                await using var held = new FileStream(locations.GetPackagePath(id), FileMode.Open, FileAccess.Read, FileShare.Read);
                Require(held.Length == fresh.FileSizeBytes &&
                    string.Equals(Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(held, ct)),
                        fresh.Sha256Checksum, StringComparison.OrdinalIgnoreCase), "New backup changed on disk.");
                Require(restores.Inspect() == null && !restores.IsRecoveryBackupReferenced(key), "Backup referenced by restore.");
                Require(await gate.GetRetentionBlockReasonUnderLockAsync(ct) == null, "Unresolved retention evidence.");
                Require(!Directory.EnumerateFileSystemEntries(storage.RetentionQuarantineDirectory).Any(), "Quarantine occupied.");
                var identity = preflight.Verify(key);
                var inspection = await safety.InspectUnderLockAsync(key, ct);
                Require(inspection.Passed, inspection.Reason);
                var archived = Path.Combine(storage.CatalogDirectory, "RetentionArchive");
                Directory.CreateDirectory(archived);
                Require(!File.GetAttributes(archived).HasFlag(FileAttributes.ReparsePoint), "Unsafe archive.");
                var name = $"{sql.OperationId:N}.finalized";
                var source = Path.Combine(storage.CatalogDirectory, "Recovery", name);
                var target = Path.Combine(archived, name);
                Require(!Path.Exists(target) && File.Exists(source), "SQL journal archive conflict.");
                ct.ThrowIfCancellationRequested();
                var op = journal.PrepareScheduled(key);
                journal.MarkDeleting(op.OperationId);
                mover.MoveVerified(key, identity);
                Require(await rows.Where(x => x.BackupHistoryId == key && !x.IsProtected && x.Sha256Checksum == victim.Sha256Checksum)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeleted, true)
                        .SetProperty(x => x.DeletedAt, (DateTime?)DateTime.UtcNow), CancellationToken.None) == 1, "Catalog conflict.");
                await tx.CommitAsync(CancellationToken.None);
                Require(recovery.Journal.Inspect().Single(x => x.OperationId == sql.OperationId) == sql, "SQL journal changed.");
                File.Move(source, target, false);
                mover.PurgeCommitted(key, identity, victim.Sha256Checksum!);
                Require(!Directory.EnumerateFileSystemEntries(storage.RetentionQuarantineDirectory).Any() &&
                    !Path.Exists(Path.Combine(storage.PackageDirectory, victim.BackupFileName)), "Package removal incomplete.");
                journal.MarkCompleted(op.OperationId);
                moved = true;
                log.LogInformation("Completed scheduled retention {OperationId} for {BackupId}", op.OperationId, key);
            });
            if (!moved) break;
        }
    }
}
