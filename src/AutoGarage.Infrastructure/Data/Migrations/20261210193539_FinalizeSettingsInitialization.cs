using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    public partial class FinalizeSettingsInitialization : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "SystemSettings",
                newName: "SystemSettings",
                newSchema: "dbo");

            migrationBuilder.AlterColumn<string>(
                name: "SettingValue",
                schema: "dbo",
                table: "SystemSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SettingKey",
                schema: "dbo",
                table: "SystemSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "dbo",
                table: "SystemSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_SystemSettings_SettingKey",
                schema: "dbo",
                table: "SystemSettings",
                column: "SettingKey",
                unique: true);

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

            migrationBuilder.Sql(@"
                UPDATE dbo.InvoiceSettings
                SET PaperSize = 'A4',
                    UpdatedAt = SYSUTCDATETIME()
                WHERE PaperSize IS NULL
                   OR LTRIM(RTRIM(PaperSize)) = '';

                UPDATE dbo.InvoiceSettings
                SET PrintCopies = 1,
                    UpdatedAt = SYSUTCDATETIME()
                WHERE PrintCopies < 1
                   OR PrintCopies > 5;
            ");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.DropIndex(
                name: "UQ_SystemSettings_SettingKey",
                schema: "dbo",
                table: "SystemSettings");

            migrationBuilder.RenameTable(
                name: "SystemSettings",
                schema: "dbo",
                newName: "SystemSettings");

            migrationBuilder.AlterColumn<string>(
                name: "SettingValue",
                table: "SystemSettings",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SettingKey",
                table: "SystemSettings",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "SystemSettings",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }
    }
}