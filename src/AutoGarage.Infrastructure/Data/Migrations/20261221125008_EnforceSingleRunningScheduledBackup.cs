using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EnforceSingleRunningScheduledBackup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BackupScheduledRuns_Status",
                schema: "dbo",
                table: "BackupScheduledRuns");

            migrationBuilder.CreateIndex(
                name: "UQ_BackupScheduledRuns_SingleRunning",
                schema: "dbo",
                table: "BackupScheduledRuns",
                column: "Status",
                unique: true,
                filter: "[Status] = 'Running'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_BackupScheduledRuns_SingleRunning",
                schema: "dbo",
                table: "BackupScheduledRuns");

            migrationBuilder.CreateIndex(
                name: "IX_BackupScheduledRuns_Status",
                schema: "dbo",
                table: "BackupScheduledRuns",
                column: "Status");
        }
    }
}
