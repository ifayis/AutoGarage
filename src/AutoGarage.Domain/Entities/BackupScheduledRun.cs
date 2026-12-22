
namespace AutoGarage.Domain.Entities;

public sealed class BackupScheduledRun
{
    public Guid BackupScheduledRunId { get; set; }

    public DateTime ScheduledAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string Status { get; set; } = "Pending";

    public Guid? BackupHistoryId { get; set; }

    public Guid? IntendedBackupHistoryId { get; set; }

    public string? FailureCode { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
