using AutoGarage.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AutoGarage.Infrastructure.Data.Configurations;

public sealed class VehicleConfiguration
    : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("Vehicles", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_Vehicles_Odometer",
                "[Odometer] >= 0");

            table.HasCheckConstraint(
                "CK_Vehicles_Model",
                "[Model] >= 1900 AND [Model] <= 9999");
        });

        builder.HasKey(x => x.VehicleId)
            .HasName("PK_Vehicles");

        builder.Property(x => x.VehicleId)
            .ValueGeneratedNever();

        builder.Property(x => x.RegistrationNumber)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Manufacturer)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.VehicleName)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(x => x.Model)
            .HasColumnType("int")
            .IsRequired();

        builder.Property(x => x.Odometer)
            .IsRequired();

        builder.Property(x => x.LastVisitedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnType("datetime2");

        builder.Property(x => x.IsDeleted)
            .HasDefaultValue(false);

        builder.Property(x => x.DeletedAt)
            .HasColumnType("datetime2");

        builder.HasIndex(x => x.RegistrationNumber)
            .IsUnique()
            .HasDatabaseName(
                "UQ_Vehicles_RegistrationNumber");

        builder.HasIndex(x => x.Manufacturer)
            .HasDatabaseName(
                "IX_Vehicles_Manufacturer");

        builder.HasIndex(x => x.VehicleName)
            .HasDatabaseName(
                "IX_Vehicles_VehicleName");

        builder.HasIndex(x => x.Model)
            .HasDatabaseName(
                "IX_Vehicles_Model");

        builder.HasIndex(x => new
        {
            x.IsDeleted,
            x.IsActive,
            x.LastVisitedAt
        })
            .HasDatabaseName(
                "IX_Vehicles_Status_LastVisitedAt");
    }
}