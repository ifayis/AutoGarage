using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupImportResponse
{
    public Guid BackupHistoryId { get; set; }
    public BackupStatus Status { get; set; }
    public bool IsVerified { get; set; }
    public string? FailureCode { get; set; }
}
