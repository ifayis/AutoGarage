
namespace AutoGarage.Application.Features.Backups;

public sealed class BackupRetentionResponse
{
    public int DailyRetentionDays { get; set; }

    public int MonthlyRetentionMonths { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
