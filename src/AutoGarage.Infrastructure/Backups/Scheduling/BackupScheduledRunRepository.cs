
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed class BackupScheduledRunRepository
    : IBackupScheduledRunRepository
{
    private readonly AutoGarageDbContext _context;

    public BackupScheduledRunRepository(
        AutoGarageDbContext context)
    {
        _context = context ??
            throw new ArgumentNullException(nameof(context));
    }

    public Task<BackupScheduledRun?> GetByScheduledTimeAsync(
        DateTime scheduledAtUtc,
        CancellationToken cancellationToken = default)
    {
        ValidateUtc(scheduledAtUtc);

        return _context.BackupScheduledRuns
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.ScheduledAtUtc == scheduledAtUtc,
                cancellationToken);
    }

    public async Task<BackupScheduledRun> CreatePendingAsync(
        DateTime scheduledAtUtc,
        CancellationToken cancellationToken = default)
    {
        ValidateUtc(scheduledAtUtc);
        cancellationToken.ThrowIfCancellationRequested();

        if (scheduledAtUtc > DateTime.UtcNow)
        {
            throw new InvalidOperationException(
                "Cannot create a pending run for a future occurrence.");
        }

        var run = new BackupScheduledRun
        {
            BackupScheduledRunId = Guid.NewGuid(),
            ScheduledAtUtc = scheduledAtUtc,
            Status = "Pending",
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.BackupScheduledRuns.Add(run);

        await _context.SaveChangesAsync(cancellationToken);

        return run;
    }


    public async Task<bool> TryClaimAsync(
        Guid scheduledRunId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var reservedId = await TryClaimWithReservationAsync(
            scheduledRunId,
            startedAtUtc,
            cancellationToken);

        return reservedId.HasValue;
    }

    public async Task<Guid?> TryClaimWithReservationAsync(
        Guid scheduledRunId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (scheduledRunId == Guid.Empty)
        {
            throw new ArgumentException(
                "Scheduled run ID is required.",
                nameof(scheduledRunId));
        }

        ValidateUtc(startedAtUtc);
        cancellationToken.ThrowIfCancellationRequested();

        var intendedBackupId = Guid.NewGuid();

        var affectedRows = await _context.BackupScheduledRuns
            .Where(x =>
                x.BackupScheduledRunId == scheduledRunId &&
                x.Status == "Pending" &&
                x.StartedAtUtc == null &&
                x.CompletedAtUtc == null &&
                x.BackupHistoryId == null &&
                x.IntendedBackupHistoryId == null &&
                x.ScheduledAtUtc <= startedAtUtc)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, "Running")
                    .SetProperty(
                        x => x.StartedAtUtc,
                        startedAtUtc)
                    .SetProperty(
                        x => x.IntendedBackupHistoryId,
                        (Guid?)intendedBackupId),
                cancellationToken);

        if (affectedRows == 0)
            return null;

        if (affectedRows != 1)
        {
            throw new InvalidOperationException(
                "Unexpected scheduled-run claim count.");
        }

        return intendedBackupId;
    }
    
    public async Task<bool> TryCompleteAsync(
        Guid scheduledRunId,
        Guid backupHistoryId,
        DateTime completedAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (scheduledRunId == Guid.Empty)
            throw new ArgumentException(
                "Scheduled run ID is required.",
                nameof(scheduledRunId));

        if (backupHistoryId == Guid.Empty)
            throw new ArgumentException(
                "Backup history ID is required.",
                nameof(backupHistoryId));

        ValidateUtc(completedAtUtc);
        cancellationToken.ThrowIfCancellationRequested();

        var verifiedBackup = await _context.BackupHistories
            .AsNoTracking()
            .AnyAsync(x =>
                x.BackupHistoryId == backupHistoryId &&
                x.BackupType == BackupType.Automatic.ToString() &&
                x.Status == BackupStatus.Completed.ToString() &&
                x.IsSuccessful &&
                x.IsEncrypted &&
                x.IsVerified &&
                x.IncludesDatabase &&
                x.IsProtected &&
                !x.IsDeleted &&
                x.FailureCode == null,
                cancellationToken);

        if (!verifiedBackup)
        {
            throw new InvalidOperationException(
                "Backup is not completed and verified in the catalog.");
        }

        var affectedRows = await _context.BackupScheduledRuns
            .Where(x =>
                x.BackupScheduledRunId == scheduledRunId &&
                x.Status == "Running" &&
                x.StartedAtUtc != null &&
                x.StartedAtUtc <= completedAtUtc &&
                x.CompletedAtUtc == null &&
                x.CompletedAtUtc == null &&
                x.BackupHistoryId == null &&
                x.IntendedBackupHistoryId == backupHistoryId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, "Completed")
                    .SetProperty(
                        x => x.CompletedAtUtc,
                        completedAtUtc)
                    .SetProperty(
                        x => x.BackupHistoryId,
                        (Guid?)backupHistoryId)
                    .SetProperty(
                        x => x.FailureCode,
                        (string?)null)
                    .SetProperty(
                        x => x.ErrorMessage,
                        (string?)null),
                cancellationToken);

        return affectedRows == 1;
    }

    public async Task<IReadOnlyList<BackupScheduledRun>>
        GetUnresolvedAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return await _context.BackupScheduledRuns
            .AsNoTracking()
            .Where(x =>
                x.Status == "Pending" ||
                x.Status == "Running")
            .OrderBy(x => x.ScheduledAtUtc)
            .ToListAsync(cancellationToken);
    }

    private static void ValidateUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Timestamp must have DateTimeKind.Utc.");
        }
    }
}
