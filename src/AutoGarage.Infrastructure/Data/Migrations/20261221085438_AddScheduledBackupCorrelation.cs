using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduledBackupCorrelation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "IntendedBackupHistoryId",
                schema: "dbo",
                table: "BackupScheduledRuns",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_BackupScheduledRuns_IntendedBackupHistoryId",
                schema: "dbo",
                table: "BackupScheduledRuns",
                column: "IntendedBackupHistoryId",
                unique: true,
                filter: "[IntendedBackupHistoryId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_BackupScheduledRuns_IntendedBackupHistoryId",
                schema: "dbo",
                table: "BackupScheduledRuns");

            migrationBuilder.DropColumn(
                name: "IntendedBackupHistoryId",
                schema: "dbo",
                table: "BackupScheduledRuns");
        }
    }
}
