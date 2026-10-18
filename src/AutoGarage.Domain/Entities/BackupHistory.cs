namespace AutoGarage.Domain.Entities;

public class BackupHistory
{
    public Guid BackupHistoryId { get; set; }

    public string BackupFileName { get; set; } = string.Empty;

    public string? BackupPath { get; set; }

    public string BackupType { get; set; } = string.Empty;

    public DateTime BackupStartedAt { get; set; }

    public DateTime? BackupCompletedAt { get; set; }

    public bool IsSuccessful { get; set; }

    public string? ErrorMessage { get; set; }

    public long? CreatedBy { get; set; }
}