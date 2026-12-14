using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicleManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Vehicles",
                schema: "dbo",
                columns: table => new
                {
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RegistrationNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Manufacturer = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Odometer = table.Column<long>(type: "bigint", nullable: false),
                    LastVisitedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicles", x => x.VehicleId);
                    table.CheckConstraint("CK_Vehicles_Odometer", "[Odometer] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "VehicleVisits",
                schema: "dbo",
                columns: table => new
                {
                    VehicleVisitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VehicleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VisitDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Odometer = table.Column<long>(type: "bigint", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VehicleVisits", x => x.VehicleVisitId);
                    table.CheckConstraint("CK_VehicleVisits_Odometer", "[Odometer] >= 0");
                    table.ForeignKey(
                        name: "FK_VehicleVisits_Vehicles",
                        column: x => x.VehicleId,
                        principalSchema: "dbo",
                        principalTable: "Vehicles",
                        principalColumn: "VehicleId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_Category",
                schema: "dbo",
                table: "Vehicles",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_Manufacturer",
                schema: "dbo",
                table: "Vehicles",
                column: "Manufacturer");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_Model",
                schema: "dbo",
                table: "Vehicles",
                column: "Model");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_Status_LastVisitedAt",
                schema: "dbo",
                table: "Vehicles",
                columns: new[] { "IsDeleted", "IsActive", "LastVisitedAt" });

            migrationBuilder.CreateIndex(
                name: "UQ_Vehicles_RegistrationNumber",
                schema: "dbo",
                table: "Vehicles",
                column: "RegistrationNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VehicleVisits_VisitDate_VehicleId",
                schema: "dbo",
                table: "VehicleVisits",
                columns: new[] { "VisitDate", "VehicleId" });

            migrationBuilder.CreateIndex(
                name: "UQ_VehicleVisits_VehicleId_VisitDate",
                schema: "dbo",
                table: "VehicleVisits",
                columns: new[] { "VehicleId", "VisitDate" },
                unique: true,
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VehicleVisits",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Vehicles",
                schema: "dbo");
        }
    }
}
