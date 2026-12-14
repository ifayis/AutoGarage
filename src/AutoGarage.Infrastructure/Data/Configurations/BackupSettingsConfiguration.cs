using AutoGarage.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AutoGarage.Infrastructure.Data.Configurations;

public sealed class BackupSettingsConfiguration
    : IEntityTypeConfiguration<BackupSettings>
{
    public void Configure(
        EntityTypeBuilder<BackupSettings> builder)
    {
        builder.ToTable("BackupSettings", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_BackupSettings_Singleton",
                "[BackupSettingsId] = " +
                "'8f3d9a71-6b24-4c85-9e12-7a50d6f2b301'");

            table.HasCheckConstraint(
                "CK_BackupSettings_TimeZone",
                "[TimeZone] = 'Asia/Muscat'");

            table.HasCheckConstraint(
                "CK_BackupSettings_DailyRetentionDays",
                "[DailyRetentionDays] BETWEEN 1 AND 365");

            table.HasCheckConstraint(
                "CK_BackupSettings_MonthlyRetentionMonths",
                "[MonthlyRetentionMonths] BETWEEN 1 AND 120");

            table.HasCheckConstraint(
                "CK_BackupSettings_ExternalBackupPath",
                "[IsExternalBackupEnabled] = 0 OR " +
                "([ExternalBackupPath] IS NOT NULL AND " +
                "LEN(LTRIM(RTRIM([ExternalBackupPath]))) > 0)");

            table.HasCheckConstraint(
                "CK_BackupSettings_EncryptionRequired",
                "[IsEncryptionRequired] = 1");

            table.HasCheckConstraint(
                "CK_BackupSettings_VerificationRequired",
                "[VerifyAfterBackup] = 1");

            table.HasCheckConstraint(
                "CK_BackupSettings_PreRestoreBackupRequired",
                "[CreatePreRestoreBackup] = 1");
        });

        builder.HasKey(x => x.BackupSettingsId);

        builder.Property(x => x.BackupSettingsId)
            .ValueGeneratedNever();


        // Automatic backup

        builder.Property(x => x.IsAutomaticBackupEnabled)
            .IsRequired();

        builder.Property(x => x.ScheduledTime)
            .HasColumnType("time(0)")
            .IsRequired();

        builder.Property(x => x.TimeZone)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.RunMissedBackupOnStartup)
            .IsRequired();


        // Retention

        builder.Property(x => x.DailyRetentionDays)
            .IsRequired();

        builder.Property(x => x.MonthlyRetentionMonths)
            .IsRequired();


        // External backup

        builder.Property(x => x.IsExternalBackupEnabled)
            .IsRequired();

        builder.Property(x => x.ExternalBackupPath)
            .HasMaxLength(2048);


        // Mandatory protection

        builder.Property(x => x.IsEncryptionRequired)
            .IsRequired();

        builder.Property(x => x.VerifyAfterBackup)
            .IsRequired();

        builder.Property(x => x.CreatePreRestoreBackup)
            .IsRequired();


        // Audit

        builder.Property(x => x.CreatedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnType("datetime2");
    }
}