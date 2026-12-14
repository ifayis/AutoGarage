using AutoGarage.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AutoGarage.Infrastructure.Data.Configurations;

public sealed class BackupHistoryConfiguration
    : IEntityTypeConfiguration<BackupHistory>
{
    public void Configure(
        EntityTypeBuilder<BackupHistory> builder)
    {
        builder.ToTable("BackupHistories", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_BackupHistories_FileSizeBytes",
                "[FileSizeBytes] IS NULL OR [FileSizeBytes] > 0");

            table.HasCheckConstraint(
                "CK_BackupHistories_PackageFormatVersion",
                "[PackageFormatVersion] IS NULL OR " +
                "[PackageFormatVersion] >= 1");

            table.HasCheckConstraint(
                "CK_BackupHistories_Status",
                "[Status] IS NULL OR [Status] IN " +
                "('Pending', 'InProgress', 'Completed', " +
                "'Failed', 'Cancelled', 'Interrupted')");

            table.HasCheckConstraint(
                "CK_BackupHistories_Sha256Checksum",
                "[Sha256Checksum] IS NULL OR " +
                "(LEN([Sha256Checksum]) = 64 AND " +
                "[Sha256Checksum] COLLATE Latin1_General_100_BIN2 " +
                "NOT LIKE '%[^0-9A-Fa-f]%')");

            table.HasCheckConstraint(
                "CK_BackupHistories_StatusSuccess",
                "[Status] IS NULL OR " +
                "([Status] = 'Completed' AND [IsSuccessful] = 1) OR " +
                "([Status] <> 'Completed' AND [IsSuccessful] = 0)");
        });

        builder.HasKey(x => x.BackupHistoryId);


        // Existing columns - preserve database types

        builder.Property(x => x.BackupFileName)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.BackupPath)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.BackupType)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.BackupStartedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.BackupCompletedAt)
            .HasColumnType("datetime2");

        builder.Property(x => x.IsSuccessful)
            .IsRequired();

        builder.Property(x => x.ErrorMessage)
            .HasColumnType("nvarchar(max)");


        // Backup execution

        builder.Property(x => x.Status)
            .HasMaxLength(30);

        builder.Property(x => x.FailureCode)
            .HasMaxLength(100);

        builder.Property(x => x.Sha256Checksum)
            .HasMaxLength(64)
            .IsUnicode(false)
            .IsFixedLength();


        // Compatibility metadata

        builder.Property(x => x.ApplicationVersion)
            .HasMaxLength(50);

        builder.Property(x => x.DatabaseName)
            .HasMaxLength(128);

        builder.Property(x => x.SqlServerVersion)
            .HasMaxLength(100);

        builder.Property(x => x.LatestMigration)
            .HasMaxLength(200);


        // Backup contents

        builder.Property(x => x.IncludesDatabase)
            .HasDefaultValue(false);

        builder.Property(x => x.IncludesApplicationFiles)
            .HasDefaultValue(false);

        builder.Property(x => x.IsEncrypted)
            .HasDefaultValue(false);

        builder.Property(x => x.EncryptionKeyId)
            .HasMaxLength(100);


        // Verification

        builder.Property(x => x.IsVerified)
            .HasDefaultValue(false);

        builder.Property(x => x.VerifiedAt)
            .HasColumnType("datetime2");

        builder.Property(x => x.VerificationError)
            .HasMaxLength(2000);


        // External backup

        builder.Property(x => x.IsExternalCopyCreated)
            .HasDefaultValue(false);

        builder.Property(x => x.ExternalBackupPath)
            .HasMaxLength(2048);

        builder.Property(x => x.ExternalCopyCreatedAt)
            .HasColumnType("datetime2");

        builder.Property(x => x.ExternalCopyError)
            .HasMaxLength(2000);


        // Retention

        builder.Property(x => x.IsMonthlyRecoveryPoint)
            .HasDefaultValue(false);

        builder.Property(x => x.IsProtected)
            .HasDefaultValue(false);

        builder.Property(x => x.RetainUntilUtc)
            .HasColumnType("datetime2");


        // Audit

        builder.Property(x => x.UpdatedAt)
            .HasColumnType("datetime2");


        // Soft deletion

        builder.Property(x => x.IsDeleted)
            .HasDefaultValue(false);

        builder.Property(x => x.DeletedAt)
            .HasColumnType("datetime2");


        // Indexes

        builder.HasIndex(x => new
        {
            x.IsDeleted,
            x.BackupStartedAt
        })
        .IsDescending(false, true)
        .HasDatabaseName(
            "IX_BackupHistories_Deleted_StartedAt");

        builder.HasIndex(x => new
        {
            x.Status,
            x.BackupStartedAt
        })
        .HasDatabaseName(
            "IX_BackupHistories_Status_StartedAt");

        builder.HasIndex(x => new
        {
            x.IsDeleted,
            x.IsProtected,
            x.RetainUntilUtc
        })
        .HasDatabaseName(
            "IX_BackupHistories_Retention");

        builder.HasIndex(x => new
        {
            x.IsMonthlyRecoveryPoint,
            x.BackupStartedAt
        })
        .HasDatabaseName(
            "IX_BackupHistories_MonthlyRecoveryPoint");
    }
}