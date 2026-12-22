
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed record BackupScheduledExecutionAssessment(
    Guid ScheduledRunId,
    Guid IntendedBackupHistoryId,
    bool CanExecuteAutomatically,
    string Reason);

internal sealed class BackupScheduledExecutionGuard
{
    private readonly AutoGarageDbContext _context;

    public BackupScheduledExecutionGuard(
        AutoGarageDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(nameof(context));
    }

    internal async Task<BackupScheduledExecutionAssessment> InspectAsync(
        Guid scheduledRunId,
        CancellationToken cancellationToken = default)
    {
        if (scheduledRunId == Guid.Empty)
        {
            throw new ArgumentException(
                "Scheduled run ID is required.",
                nameof(scheduledRunId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var run = await _context.BackupScheduledRuns
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.BackupScheduledRunId == scheduledRunId,
                cancellationToken);

        if (run is null)
        {
            throw new InvalidOperationException(
                "Scheduled run was not found.");
        }

        var intendedId =
            run.IntendedBackupHistoryId ?? Guid.Empty;

        if (run.Status != "Running" ||
            run.StartedAtUtc is null ||
            run.CompletedAtUtc is not null ||
            run.BackupHistoryId is not null ||
            intendedId == Guid.Empty)
        {
            return new BackupScheduledExecutionAssessment(
                scheduledRunId,
                intendedId,
                false,
                "Scheduled run is not in a valid claimed state.");
        }

        var historyExists = await _context.BackupHistories
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                x => x.BackupHistoryId == intendedId,
                cancellationToken);

        if (historyExists)
        {
            return new BackupScheduledExecutionAssessment(
                scheduledRunId,
                intendedId,
                false,
                "Backup history already exists. Recovery review required.");
        }

        var anotherRunning = await _context.BackupScheduledRuns
            .AsNoTracking()
            .AnyAsync(
                x => x.BackupScheduledRunId != scheduledRunId &&
                     x.Status == "Running",
                cancellationToken);

        if (anotherRunning)
        {
            return new BackupScheduledExecutionAssessment(
                scheduledRunId,
                intendedId,
                false,
                "Another scheduled run is unresolved.");
        }

        return new BackupScheduledExecutionAssessment(
            scheduledRunId,
            intendedId,
            false,
            "Database state is consistent, but execution ownership " +
            "and recovery-gate authorization are not established.");
    }
}