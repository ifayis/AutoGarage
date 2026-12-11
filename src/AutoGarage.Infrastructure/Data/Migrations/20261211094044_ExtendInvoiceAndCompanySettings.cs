using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExtendInvoiceAndCompanySettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ShowAmountInWords",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShowBankDetails",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShowCustomerBalance",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "BankAccountHolderName",
                table: "CompanySettings",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankAccountNumber",
                table: "CompanySettings",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankName",
                table: "CompanySettings",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShowAmountInWords",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "ShowBankDetails",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "ShowCustomerBalance",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "BankAccountHolderName",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "BankAccountNumber",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "BankName",
                table: "CompanySettings");
        }
    }
}
