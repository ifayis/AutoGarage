
using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Backups;

public sealed class UpdateBackupRetentionRequest
{
    [Range(1, int.MaxValue)]
    public int DailyRetentionDays { get; set; }

    [Range(1, int.MaxValue)]
    public int MonthlyRetentionMonths { get; set; }
}
