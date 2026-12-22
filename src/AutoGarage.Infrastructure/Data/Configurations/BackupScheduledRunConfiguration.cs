
using AutoGarage.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AutoGarage.Infrastructure.Data.Configurations;

public sealed class BackupScheduledRunConfiguration
    : IEntityTypeConfiguration<BackupScheduledRun>
{
    public void Configure(
        EntityTypeBuilder<BackupScheduledRun> builder)
    {
        builder.ToTable("BackupScheduledRuns", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_BackupScheduledRuns_Status",
                "[Status] IN ('Pending', 'Running', " +
                "'Completed', 'Failed')");

            table.HasCheckConstraint(
                "CK_BackupScheduledRuns_ExecutionPeriod",
                "[CompletedAtUtc] IS NULL OR " +
                "([StartedAtUtc] IS NOT NULL AND " +
                "[CompletedAtUtc] >= [StartedAtUtc])");
        });

        builder.HasKey(x => x.BackupScheduledRunId);

        builder.Property(x => x.BackupScheduledRunId)
            .ValueGeneratedNever();

        builder.Property(x => x.ScheduledAtUtc)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.StartedAtUtc)
            .HasColumnType("datetime2");

        builder.Property(x => x.CompletedAtUtc)
            .HasColumnType("datetime2");

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.FailureCode)
            .HasMaxLength(100);

        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(2000);

        builder.HasIndex(x => x.ScheduledAtUtc)
            .IsUnique()
            .HasDatabaseName(
                "UQ_BackupScheduledRuns_ScheduledAtUtc");


        builder.HasIndex(
                x => x.Status,
                "IX_BackupScheduledRuns_Status")
            .HasDatabaseName("IX_BackupScheduledRuns_Status");

        builder.HasIndex(
                x => x.Status,
                "UQ_BackupScheduledRuns_SingleRunning")
            .IsUnique()
            .HasFilter("[Status] = 'Running'")
            .HasDatabaseName(
                "UQ_BackupScheduledRuns_SingleRunning");

        builder.HasIndex(x => x.BackupHistoryId)
            .HasDatabaseName(
                "IX_BackupScheduledRuns_BackupHistoryId");

        builder.HasOne<BackupHistory>()
            .WithMany()
            .HasForeignKey(x => x.BackupHistoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.IntendedBackupHistoryId)
            .HasColumnType("uniqueidentifier");

        builder.HasIndex(x => x.IntendedBackupHistoryId)
            .IsUnique()
            .HasFilter("[IntendedBackupHistoryId] IS NOT NULL")
            .HasDatabaseName(
                "UQ_BackupScheduledRuns_IntendedBackupHistoryId");

        builder.HasIndex(x => x.Status)
            .IsUnique()
            .HasFilter("[Status] = 'Running'")
            .HasDatabaseName(
                "UQ_BackupScheduledRuns_SingleRunning");
    }
}
