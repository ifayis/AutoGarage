
namespace AutoGarage.Application.Features.Backups;

public sealed class BackupRetentionPreviewItem
{
    public Guid BackupHistoryId { get; set; }

    public string BackupFileName { get; set; } = string.Empty;

    public DateTime? BackupCompletedAt { get; set; }

    public bool IsMonthlyRecoveryPoint { get; set; }

    public bool IsProtected { get; set; }

    public string Decision { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;
}
