using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBackupSettingsAndHistoryUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "BackupHistories",
                newName: "BackupHistories",
                newSchema: "dbo");

            migrationBuilder.AddColumn<string>(
                name: "ApplicationVersion",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DatabaseName",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                schema: "dbo",
                table: "BackupHistories",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DeletedBy",
                schema: "dbo",
                table: "BackupHistories",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EncryptionKeyId",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalBackupPath",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExternalCopyCreatedAt",
                schema: "dbo",
                table: "BackupHistories",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalCopyError",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureCode",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "FileSizeBytes",
                schema: "dbo",
                table: "BackupHistories",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IncludesApplicationFiles",
                schema: "dbo",
                table: "BackupHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IncludesDatabase",
                schema: "dbo",
                table: "BackupHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                schema: "dbo",
                table: "BackupHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsEncrypted",
                schema: "dbo",
                table: "BackupHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsExternalCopyCreated",
                schema: "dbo",
                table: "BackupHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsMonthlyRecoveryPoint",
                schema: "dbo",
                table: "BackupHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsProtected",
                schema: "dbo",
                table: "BackupHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVerified",
                schema: "dbo",
                table: "BackupHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LatestMigration",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PackageFormatVersion",
                schema: "dbo",
                table: "BackupHistories",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RetainUntilUtc",
                schema: "dbo",
                table: "BackupHistories",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sha256Checksum",
                schema: "dbo",
                table: "BackupHistories",
                type: "char(64)",
                unicode: false,
                fixedLength: true,
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SqlServerVersion",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                schema: "dbo",
                table: "BackupHistories",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "UpdatedBy",
                schema: "dbo",
                table: "BackupHistories",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationError",
                schema: "dbo",
                table: "BackupHistories",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAt",
                schema: "dbo",
                table: "BackupHistories",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "VerifiedBy",
                schema: "dbo",
                table: "BackupHistories",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BackupSettings",
                schema: "dbo",
                columns: table => new
                {
                    BackupSettingsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsAutomaticBackupEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ScheduledTime = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    TimeZone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RunMissedBackupOnStartup = table.Column<bool>(type: "bit", nullable: false),
                    DailyRetentionDays = table.Column<int>(type: "int", nullable: false),
                    MonthlyRetentionMonths = table.Column<int>(type: "int", nullable: false),
                    IsExternalBackupEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ExternalBackupPath = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    IsEncryptionRequired = table.Column<bool>(type: "bit", nullable: false),
                    VerifyAfterBackup = table.Column<bool>(type: "bit", nullable: false),
                    CreatePreRestoreBackup = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackupSettings", x => x.BackupSettingsId);
                    table.CheckConstraint("CK_BackupSettings_DailyRetentionDays", "[DailyRetentionDays] BETWEEN 1 AND 365");
                    table.CheckConstraint("CK_BackupSettings_EncryptionRequired", "[IsEncryptionRequired] = 1");
                    table.CheckConstraint("CK_BackupSettings_ExternalBackupPath", "[IsExternalBackupEnabled] = 0 OR ([ExternalBackupPath] IS NOT NULL AND LEN(LTRIM(RTRIM([ExternalBackupPath]))) > 0)");
                    table.CheckConstraint("CK_BackupSettings_MonthlyRetentionMonths", "[MonthlyRetentionMonths] BETWEEN 1 AND 120");
                    table.CheckConstraint("CK_BackupSettings_PreRestoreBackupRequired", "[CreatePreRestoreBackup] = 1");
                    table.CheckConstraint("CK_BackupSettings_Singleton", "[BackupSettingsId] = '8f3d9a71-6b24-4c85-9e12-7a50d6f2b301'");
                    table.CheckConstraint("CK_BackupSettings_TimeZone", "[TimeZone] = 'Asia/Muscat'");
                    table.CheckConstraint("CK_BackupSettings_VerificationRequired", "[VerifyAfterBackup] = 1");
                });

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_Deleted_StartedAt",
                schema: "dbo",
                table: "BackupHistories",
                columns: new[] { "IsDeleted", "BackupStartedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_MonthlyRecoveryPoint",
                schema: "dbo",
                table: "BackupHistories",
                columns: new[] { "IsMonthlyRecoveryPoint", "BackupStartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_Retention",
                schema: "dbo",
                table: "BackupHistories",
                columns: new[] { "IsDeleted", "IsProtected", "RetainUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BackupHistories_Status_StartedAt",
                schema: "dbo",
                table: "BackupHistories",
                columns: new[] { "Status", "BackupStartedAt" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_BackupHistories_FileSizeBytes",
                schema: "dbo",
                table: "BackupHistories",
                sql: "[FileSizeBytes] IS NULL OR [FileSizeBytes] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BackupHistories_PackageFormatVersion",
                schema: "dbo",
                table: "BackupHistories",
                sql: "[PackageFormatVersion] IS NULL OR [PackageFormatVersion] >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BackupHistories_Sha256Checksum",
                schema: "dbo",
                table: "BackupHistories",
                sql: "[Sha256Checksum] IS NULL OR (LEN([Sha256Checksum]) = 64 AND [Sha256Checksum] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-Fa-f]%')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BackupHistories_Status",
                schema: "dbo",
                table: "BackupHistories",
                sql: "[Status] IS NULL OR [Status] IN ('Pending', 'InProgress', 'Completed', 'Failed', 'Cancelled', 'Interrupted')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BackupHistories_StatusSuccess",
                schema: "dbo",
                table: "BackupHistories",
                sql: "[Status] IS NULL OR ([Status] = 'Completed' AND [IsSuccessful] = 1) OR ([Status] <> 'Completed' AND [IsSuccessful] = 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BackupSettings",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_BackupHistories_Deleted_StartedAt",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropIndex(
                name: "IX_BackupHistories_MonthlyRecoveryPoint",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropIndex(
                name: "IX_BackupHistories_Retention",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropIndex(
                name: "IX_BackupHistories_Status_StartedAt",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BackupHistories_FileSizeBytes",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BackupHistories_PackageFormatVersion",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BackupHistories_Sha256Checksum",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BackupHistories_Status",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BackupHistories_StatusSuccess",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "ApplicationVersion",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "DatabaseName",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "EncryptionKeyId",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "ExternalBackupPath",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "ExternalCopyCreatedAt",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "ExternalCopyError",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "FailureCode",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "FileSizeBytes",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "IncludesApplicationFiles",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "IncludesDatabase",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "IsEncrypted",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "IsExternalCopyCreated",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "IsMonthlyRecoveryPoint",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "IsProtected",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "IsVerified",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "LatestMigration",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "PackageFormatVersion",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "RetainUntilUtc",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "Sha256Checksum",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "SqlServerVersion",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "VerificationError",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.DropColumn(
                name: "VerifiedBy",
                schema: "dbo",
                table: "BackupHistories");

            migrationBuilder.RenameTable(
                name: "BackupHistories",
                schema: "dbo",
                newName: "BackupHistories");
        }
    }
}
