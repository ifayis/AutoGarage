using AutoGarage.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AutoGarage.Infrastructure.Data.Configurations;

public sealed class VehicleVisitConfiguration
    : IEntityTypeConfiguration<VehicleVisit>
{
    public void Configure(
        EntityTypeBuilder<VehicleVisit> builder)
    {
        builder.ToTable("VehicleVisits", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_VehicleVisits_Odometer",
                "[Odometer] >= 0");
        });

        builder.HasKey(x => x.VehicleVisitId)
            .HasName("PK_VehicleVisits");

        builder.Property(x => x.VehicleVisitId)
            .ValueGeneratedNever();

        builder.Property(x => x.VehicleId)
            .IsRequired();

        builder.Property(x => x.VisitDate)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.Odometer)
            .IsRequired();

        builder.Property(x => x.Notes)
            .HasMaxLength(1000);

        builder.Property(x => x.CreatedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnType("datetime2");

        builder.HasOne(x => x.Vehicle)
            .WithMany(x => x.Visits)
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName(
                "FK_VehicleVisits_Vehicles");

        builder.HasIndex(x => new
        {
            x.VehicleId,
            x.VisitDate
        })
            .IsUnique()
            .IsDescending(false, true)
            .HasDatabaseName(
                "UQ_VehicleVisits_VehicleId_VisitDate");

        builder.HasIndex(x => new
        {
            x.VisitDate,
            x.VehicleId
        })
            .HasDatabaseName(
                "IX_VehicleVisits_VisitDate_VehicleId");
    }
}