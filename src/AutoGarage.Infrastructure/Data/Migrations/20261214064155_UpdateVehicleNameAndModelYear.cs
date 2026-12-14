using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    public partial class UpdateVehicleNameAndModelYear
        : Migration
    {
        protected override void Up(
            MigrationBuilder migrationBuilder)
        {
            // Rename Category to VehicleName

            migrationBuilder.RenameColumn(
                name: "Category",
                schema: "dbo",
                table: "Vehicles",
                newName: "VehicleName");

            // Rename the existing index

            migrationBuilder.RenameIndex(
                name: "IX_Vehicles_Category",
                schema: "dbo",
                table: "Vehicles",
                newName: "IX_Vehicles_VehicleName");

            // Increase VehicleName maximum length

            migrationBuilder.AlterColumn<string>(
                name: "VehicleName",
                schema: "dbo",
                table: "Vehicles",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            // Convert Model to integer

            migrationBuilder.AlterColumn<int>(
                name: "Model",
                schema: "dbo",
                table: "Vehicles",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150);

            // Add registration year constraint

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vehicles_Model",
                schema: "dbo",
                table: "Vehicles",
                sql: "[Model] >= 1900 AND [Model] <= 9999");
        }

        protected override void Down(
            MigrationBuilder migrationBuilder)
        {
            // Remove registration year constraint

            migrationBuilder.DropCheckConstraint(
                name: "CK_Vehicles_Model",
                schema: "dbo",
                table: "Vehicles");

            // Restore Model to string

            migrationBuilder.AlterColumn<string>(
                name: "Model",
                schema: "dbo",
                table: "Vehicles",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            // Restore original maximum length

            migrationBuilder.AlterColumn<string>(
                name: "VehicleName",
                schema: "dbo",
                table: "Vehicles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150);

            // Restore original column name

            migrationBuilder.RenameColumn(
                name: "VehicleName",
                schema: "dbo",
                table: "Vehicles",
                newName: "Category");

            // Restore original index name

            migrationBuilder.RenameIndex(
                name: "IX_Vehicles_VehicleName",
                schema: "dbo",
                table: "Vehicles",
                newName: "IX_Vehicles_Category");
        }
    }
}