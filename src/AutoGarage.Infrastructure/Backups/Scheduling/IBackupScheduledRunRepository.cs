
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Backups.Scheduling;

internal interface IBackupScheduledRunRepository
{
    Task<BackupScheduledRun?> GetByScheduledTimeAsync(
        DateTime scheduledAtUtc,
        CancellationToken cancellationToken = default);

    Task<BackupScheduledRun> CreatePendingAsync(
        DateTime scheduledAtUtc,
        CancellationToken cancellationToken = default);

    Task<bool> TryClaimAsync(
        Guid scheduledRunId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken = default);

    Task<bool> TryCompleteAsync(
        Guid scheduledRunId,
        Guid backupHistoryId,
        DateTime completedAtUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupScheduledRun>> GetUnresolvedAsync(
        CancellationToken cancellationToken = default);

    Task<Guid?> TryClaimWithReservationAsync(
        Guid scheduledRunId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken = default);
}
