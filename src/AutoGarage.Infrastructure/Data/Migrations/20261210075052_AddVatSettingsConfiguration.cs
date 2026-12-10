using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVatSettingsConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "VatSettings",
                newName: "VatSettings",
                newSchema: "dbo");

            migrationBuilder.AlterColumn<decimal>(
                name: "VatRate",
                schema: "dbo",
                table: "VatSettings",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AlterColumn<DateTime>(
                name: "EffectiveTo",
                schema: "dbo",
                table: "VatSettings",
                type: "date",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "EffectiveFrom",
                schema: "dbo",
                table: "VatSettings",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.CreateIndex(
                name: "UQ_VatSettings_EffectiveFrom",
                schema: "dbo",
                table: "VatSettings",
                column: "EffectiveFrom",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_VatSettings_OpenEndedPeriod",
                schema: "dbo",
                table: "VatSettings",
                column: "EffectiveTo",
                unique: true,
                filter: "[EffectiveTo] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_VatSettings_EffectivePeriod",
                schema: "dbo",
                table: "VatSettings",
                sql: "[EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_VatSettings_VatRate",
                schema: "dbo",
                table: "VatSettings",
                sql: "[VatRate] BETWEEN 0 AND 100");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_VatSettings_EffectiveFrom",
                schema: "dbo",
                table: "VatSettings");

            migrationBuilder.DropIndex(
                name: "UQ_VatSettings_OpenEndedPeriod",
                schema: "dbo",
                table: "VatSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_VatSettings_EffectivePeriod",
                schema: "dbo",
                table: "VatSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_VatSettings_VatRate",
                schema: "dbo",
                table: "VatSettings");

            migrationBuilder.RenameTable(
                name: "VatSettings",
                schema: "dbo",
                newName: "VatSettings");

            migrationBuilder.AlterColumn<decimal>(
                name: "VatRate",
                table: "VatSettings",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(5,2)",
                oldPrecision: 5,
                oldScale: 2);

            migrationBuilder.AlterColumn<DateTime>(
                name: "EffectiveTo",
                table: "VatSettings",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "EffectiveFrom",
                table: "VatSettings",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "date");
        }
    }
}
