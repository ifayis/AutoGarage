using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBackupScheduledRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BackupScheduledRuns",
                schema: "dbo",
                columns: table => new
                {
                    BackupScheduledRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    BackupHistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FailureCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackupScheduledRuns", x => x.BackupScheduledRunId);
                    table.CheckConstraint("CK_BackupScheduledRuns_ExecutionPeriod", "[CompletedAtUtc] IS NULL OR ([StartedAtUtc] IS NOT NULL AND [CompletedAtUtc] >= [StartedAtUtc])");
                    table.CheckConstraint("CK_BackupScheduledRuns_Status", "[Status] IN ('Pending', 'Running', 'Completed', 'Failed')");
                    table.ForeignKey(
                        name: "FK_BackupScheduledRuns_BackupHistories_BackupHistoryId",
                        column: x => x.BackupHistoryId,
                        principalSchema: "dbo",
                        principalTable: "BackupHistories",
                        principalColumn: "BackupHistoryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BackupScheduledRuns_BackupHistoryId",
                schema: "dbo",
                table: "BackupScheduledRuns",
                column: "BackupHistoryId");

            migrationBuilder.CreateIndex(
                name: "IX_BackupScheduledRuns_Status",
                schema: "dbo",
                table: "BackupScheduledRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "UQ_BackupScheduledRuns_ScheduledAtUtc",
                schema: "dbo",
                table: "BackupScheduledRuns",
                column: "ScheduledAtUtc",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BackupScheduledRuns",
                schema: "dbo");
        }
    }
}
