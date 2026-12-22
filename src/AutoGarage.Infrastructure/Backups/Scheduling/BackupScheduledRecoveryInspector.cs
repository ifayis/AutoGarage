
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal sealed record BackupScheduledRecoveryAssessment(
    Guid ScheduledRunId,
    Guid? IntendedBackupHistoryId,
    string ScheduledRunStatus,
    string? BackupStatus,
    string Classification,
    bool RequiresManualReview,
    string Message);

internal sealed class BackupScheduledRecoveryInspector
{
    private readonly AutoGarageDbContext _context;

    public BackupScheduledRecoveryInspector(
        AutoGarageDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(nameof(context));
    }

    internal async Task<IReadOnlyList<BackupScheduledRecoveryAssessment>>
        InspectAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var runs = await _context.BackupScheduledRuns
            .AsNoTracking()
            .Where(x => x.Status == "Running")
            .OrderBy(x => x.ScheduledAtUtc)
            .ToListAsync(cancellationToken);

        var assessments =
            new List<BackupScheduledRecoveryAssessment>();

        foreach (var run in runs)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var intendedId = run.IntendedBackupHistoryId;

            if (!intendedId.HasValue ||
                intendedId.Value == Guid.Empty)
            {
                assessments.Add(new(
                    run.BackupScheduledRunId,
                    intendedId,
                    run.Status,
                    null,
                    "MissingReservation",
                    true,
                    "Running scheduled backup has no valid " +
                    "reserved backup ID."));

                continue;
            }

            var history = await _context.BackupHistories
                .IgnoreQueryFilters()
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.BackupHistoryId == intendedId.Value,
                    cancellationToken);

            if (history is null)
            {
                assessments.Add(new(
                    run.BackupScheduledRunId,
                    intendedId,
                    run.Status,
                    null,
                    "MissingBackupHistory",
                    true,
                    "No matching backup history exists. " +
                    "Execution state is uncertain."));

                continue;
            }

            string classification;
            string message;

            if (history.BackupType !=
                BackupType.Automatic.ToString())
            {
                classification = "BackupTypeMismatch";
                message =
                    "Reserved backup does not have Automatic type.";
            }
            else if (history.Status ==
                     BackupStatus.Completed.ToString() &&
                     history.IsSuccessful &&
                     history.IsEncrypted &&
                     history.IsVerified &&
                     history.IncludesDatabase &&
                     history.IsProtected &&
                     !history.IsDeleted &&
                     history.FailureCode is null)
            {
                classification = "CatalogCompleted";
                message =
                    "Backup catalog reports completed and verified. " +
                    "Package and recovery journal still require validation.";
            }
            else if (history.Status ==
                     BackupStatus.InProgress.ToString())
            {
                classification = "BackupInProgress";
                message =
                    "Backup did not reach confirmed catalog completion. " +
                    "SQL backup recovery journal requires inspection.";
            }
            else if (history.Status ==
                     BackupStatus.Failed.ToString() ||
                     history.Status ==
                     BackupStatus.Cancelled.ToString())
            {
                classification = "BackupFailedOrCancelled";
                message =
                    "Catalog reports failure or cancellation. " +
                    "Preserve evidence for recovery review.";
            }
            else
            {
                classification = "InconsistentCatalog";
                message =
                    "Backup catalog has unexpected or incomplete metadata.";
            }

            assessments.Add(new(
                run.BackupScheduledRunId,
                intendedId,
                run.Status,
                history.Status,
                classification,
                true,
                message));
        }

        return assessments;
    }
}
