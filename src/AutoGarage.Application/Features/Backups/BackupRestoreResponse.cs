using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupRestoreResponse
{
    public Guid BackupHistoryId { get; set; }
    public Guid? PreRestoreBackupId { get; set; }
    public bool IsSuccessful { get; set; }
    public string? FailureCode { get; set; }
}
