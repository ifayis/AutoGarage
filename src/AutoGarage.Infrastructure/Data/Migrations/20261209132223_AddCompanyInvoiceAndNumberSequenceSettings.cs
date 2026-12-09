using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyInvoiceAndNumberSequenceSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "NumberSequences",
                newName: "NumberSequences",
                newSchema: "dbo");

            migrationBuilder.AlterColumn<string>(
                name: "InvoiceNumber",
                table: "Sales",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "PurchaseNumber",
                table: "Purchases",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<bool>(
                name: "AutoOpenPrintDialog",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PaperSize",
                table: "InvoiceSettings",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "PrintCopies",
                table: "InvoiceSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "ShowBarcode",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShowCRNumber",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShowCashierName",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShowProductCode",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShowVATIN",
                table: "InvoiceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "SequenceName",
                schema: "dbo",
                table: "NumberSequences",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Prefix",
                schema: "dbo",
                table: "NumberSequences",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "UQ_Sales_InvoiceNumber",
                table: "Sales",
                column: "InvoiceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Purchases_PurchaseNumber",
                table: "Purchases",
                column: "PurchaseNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_NumberSequences_SequenceName",
                schema: "dbo",
                table: "NumberSequences",
                column: "SequenceName",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_NumberSequences_CurrentNumber",
                schema: "dbo",
                table: "NumberSequences",
                sql: "[CurrentNumber] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NumberSequences_NumberLength",
                schema: "dbo",
                table: "NumberSequences",
                sql: "[NumberLength] BETWEEN 1 AND 18");

            migrationBuilder.Sql(@"
            IF NOT EXISTS
            (
                SELECT 1
                FROM dbo.NumberSequences
                WHERE SequenceName = 'SalesInvoice'
            )
            BEGIN
                INSERT INTO dbo.NumberSequences
                (
                    NumberSequenceId,
                    SequenceName,
                    Prefix,
                    CurrentNumber,
                    NumberLength,
                    IsActive
                )
                VALUES
                (
                    NEWID(),
                    'SalesInvoice',
                    'INV-',
                    0,
                    8,
                    1
                );
            END;

            IF NOT EXISTS
            (
                SELECT 1
                FROM dbo.NumberSequences
                WHERE SequenceName = 'Purchase'
            )
            BEGIN
                INSERT INTO dbo.NumberSequences
                (
                    NumberSequenceId,
                    SequenceName,
                    Prefix,
                    CurrentNumber,
                    NumberLength,
                    IsActive
                )
                VALUES
                (
                    NEWID(),
                    'Purchase',
                    'PUR-',
                    0,
                    8,
                    1
                );
            END;
        ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_Sales_InvoiceNumber",
                table: "Sales");

            migrationBuilder.DropIndex(
                name: "UQ_Purchases_PurchaseNumber",
                table: "Purchases");

            migrationBuilder.DropIndex(
                name: "UQ_NumberSequences_SequenceName",
                schema: "dbo",
                table: "NumberSequences");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NumberSequences_CurrentNumber",
                schema: "dbo",
                table: "NumberSequences");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NumberSequences_NumberLength",
                schema: "dbo",
                table: "NumberSequences");

            migrationBuilder.DropColumn(
                name: "AutoOpenPrintDialog",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "PaperSize",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "PrintCopies",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "ShowBarcode",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "ShowCRNumber",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "ShowCashierName",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "ShowProductCode",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "ShowVATIN",
                table: "InvoiceSettings");

            migrationBuilder.RenameTable(
                name: "NumberSequences",
                schema: "dbo",
                newName: "NumberSequences");

            migrationBuilder.AlterColumn<string>(
                name: "InvoiceNumber",
                table: "Sales",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "PurchaseNumber",
                table: "Purchases",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "SequenceName",
                table: "NumberSequences",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Prefix",
                table: "NumberSequences",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);
        }
    }
}
