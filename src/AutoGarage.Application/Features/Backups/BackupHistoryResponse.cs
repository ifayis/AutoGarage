using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupHistoryResponse
{
    public Guid BackupHistoryId { get; set; }
    public string BackupFileName { get; set; } = string.Empty;
    public BackupType? BackupType { get; set; }
    public BackupStatus? Status { get; set; }
    public DateTime BackupStartedAt { get; set; }
    public DateTime? BackupCompletedAt { get; set; }
    public bool IsSuccessful { get; set; }
    public string? FailureCode { get; set; }
    public long? FileSizeBytes { get; set; }
    public string? Sha256Checksum { get; set; }
    public int? PackageFormatVersion { get; set; }
    public string? ApplicationVersion { get; set; }
    public string? SqlServerVersion { get; set; }
    public string? LatestMigration { get; set; }
    public bool IncludesDatabase { get; set; }
    public bool IncludesApplicationFiles { get; set; }
    public bool IsEncrypted { get; set; }
    public bool IsVerified { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public bool IsExternalCopyCreated { get; set; }
    public bool IsMonthlyRecoveryPoint { get; set; }
    public bool IsProtected { get; set; }
    public DateTime? RetainUntilUtc { get; set; }
    public long? CreatedBy { get; set; }
}
