namespace AutoGarage.Domain.Entities;

public class BackupHistory
{
    // Existing properties

    public Guid BackupHistoryId { get; set; }

    public string BackupFileName { get; set; } = string.Empty;

    public string? BackupPath { get; set; }

    public string BackupType { get; set; } = string.Empty;

    public DateTime BackupStartedAt { get; set; }

    public DateTime? BackupCompletedAt { get; set; }

    public bool IsSuccessful { get; set; }

    public string? ErrorMessage { get; set; }

    public long? CreatedBy { get; set; }


    // Backup execution

    public string? Status { get; set; }

    public string? FailureCode { get; set; }

    public long? FileSizeBytes { get; set; }

    public string? Sha256Checksum { get; set; }

    public int? PackageFormatVersion { get; set; }


    // Backup compatibility

    public string? ApplicationVersion { get; set; }

    public string? DatabaseName { get; set; }

    public string? SqlServerVersion { get; set; }

    public string? LatestMigration { get; set; }


    // Backup contents

    public bool IncludesDatabase { get; set; }

    public bool IncludesApplicationFiles { get; set; }

    public bool IsEncrypted { get; set; }

    public string? EncryptionKeyId { get; set; }


    // Backup verification

    public bool IsVerified { get; set; }

    public DateTime? VerifiedAt { get; set; }

    public long? VerifiedBy { get; set; }

    public string? VerificationError { get; set; }


    // External backup

    public bool IsExternalCopyCreated { get; set; }

    public string? ExternalBackupPath { get; set; }

    public DateTime? ExternalCopyCreatedAt { get; set; }

    public string? ExternalCopyError { get; set; }


    // Retention management

    public bool IsMonthlyRecoveryPoint { get; set; }

    public bool IsProtected { get; set; }

    public DateTime? RetainUntilUtc { get; set; }


    // Audit information

    public DateTime? UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }


    // Soft deletion

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public long? DeletedBy { get; set; }
}