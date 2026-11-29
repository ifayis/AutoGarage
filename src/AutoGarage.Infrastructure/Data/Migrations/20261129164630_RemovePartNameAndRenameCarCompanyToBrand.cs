using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemovePartNameAndRenameCarCompanyToBrand : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SupplierInvoiceNo",
                table: "Purchases");

            migrationBuilder.DropColumn(
                name: "PartName",
                schema: "dbo",
                table: "Products");

            migrationBuilder.RenameColumn(
                name: "CarCompany",
                schema: "dbo",
                table: "Products",
                newName: "Brand");

            migrationBuilder.RenameIndex(
                name: "IX_Products_CarCompany",
                schema: "dbo",
                table: "Products",
                newName: "IX_Products_Brand");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Brand",
                schema: "dbo",
                table: "Products",
                newName: "CarCompany");

            migrationBuilder.RenameIndex(
                name: "IX_Products_Brand",
                schema: "dbo",
                table: "Products",
                newName: "IX_Products_CarCompany");

            migrationBuilder.AddColumn<string>(
                name: "SupplierInvoiceNo",
                table: "Purchases",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PartName",
                schema: "dbo",
                table: "Products",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);
        }
    }
}
