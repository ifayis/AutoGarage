BEGIN TRANSACTION;
GO

ALTER SCHEMA [dbo] TRANSFER [BackupHistories];
GO

ALTER TABLE [dbo].[BackupHistories] ADD [ApplicationVersion] nvarchar(50) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [DatabaseName] nvarchar(128) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [DeletedAt] datetime2 NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [DeletedBy] bigint NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [EncryptionKeyId] nvarchar(100) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [ExternalBackupPath] nvarchar(2048) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [ExternalCopyCreatedAt] datetime2 NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [ExternalCopyError] nvarchar(2000) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [FailureCode] nvarchar(100) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [FileSizeBytes] bigint NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [IncludesApplicationFiles] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [dbo].[BackupHistories] ADD [IncludesDatabase] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [dbo].[BackupHistories] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [dbo].[BackupHistories] ADD [IsEncrypted] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [dbo].[BackupHistories] ADD [IsExternalCopyCreated] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [dbo].[BackupHistories] ADD [IsMonthlyRecoveryPoint] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [dbo].[BackupHistories] ADD [IsProtected] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [dbo].[BackupHistories] ADD [IsVerified] bit NOT NULL DEFAULT CAST(0 AS bit);
GO

ALTER TABLE [dbo].[BackupHistories] ADD [LatestMigration] nvarchar(200) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [PackageFormatVersion] int NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [RetainUntilUtc] datetime2 NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [Sha256Checksum] char(64) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [SqlServerVersion] nvarchar(100) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [Status] nvarchar(30) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [UpdatedAt] datetime2 NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [UpdatedBy] bigint NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [VerificationError] nvarchar(2000) NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [VerifiedAt] datetime2 NULL;
GO

ALTER TABLE [dbo].[BackupHistories] ADD [VerifiedBy] bigint NULL;
GO

CREATE TABLE [dbo].[BackupSettings] (
    [BackupSettingsId] uniqueidentifier NOT NULL,
    [IsAutomaticBackupEnabled] bit NOT NULL,
    [ScheduledTime] time(0) NOT NULL,
    [TimeZone] nvarchar(50) NOT NULL,
    [RunMissedBackupOnStartup] bit NOT NULL,
    [DailyRetentionDays] int NOT NULL,
    [MonthlyRetentionMonths] int NOT NULL,
    [IsExternalBackupEnabled] bit NOT NULL,
    [ExternalBackupPath] nvarchar(2048) NULL,
    [IsEncryptionRequired] bit NOT NULL,
    [VerifyAfterBackup] bit NOT NULL,
    [CreatePreRestoreBackup] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] bigint NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] bigint NULL,
    CONSTRAINT [PK_BackupSettings] PRIMARY KEY ([BackupSettingsId]),
    CONSTRAINT [CK_BackupSettings_DailyRetentionDays] CHECK ([DailyRetentionDays] BETWEEN 1 AND 365),
    CONSTRAINT [CK_BackupSettings_EncryptionRequired] CHECK ([IsEncryptionRequired] = 1),
    CONSTRAINT [CK_BackupSettings_ExternalBackupPath] CHECK ([IsExternalBackupEnabled] = 0 OR ([ExternalBackupPath] IS NOT NULL AND LEN(LTRIM(RTRIM([ExternalBackupPath]))) > 0)),
    CONSTRAINT [CK_BackupSettings_MonthlyRetentionMonths] CHECK ([MonthlyRetentionMonths] BETWEEN 1 AND 120),
    CONSTRAINT [CK_BackupSettings_PreRestoreBackupRequired] CHECK ([CreatePreRestoreBackup] = 1),
    CONSTRAINT [CK_BackupSettings_Singleton] CHECK ([BackupSettingsId] = '8f3d9a71-6b24-4c85-9e12-7a50d6f2b301'),
    CONSTRAINT [CK_BackupSettings_TimeZone] CHECK ([TimeZone] = 'Asia/Muscat'),
    CONSTRAINT [CK_BackupSettings_VerificationRequired] CHECK ([VerifyAfterBackup] = 1)
);
GO

CREATE INDEX [IX_BackupHistories_Deleted_StartedAt] ON [dbo].[BackupHistories] ([IsDeleted], [BackupStartedAt] DESC);
GO

CREATE INDEX [IX_BackupHistories_MonthlyRecoveryPoint] ON [dbo].[BackupHistories] ([IsMonthlyRecoveryPoint], [BackupStartedAt]);
GO

CREATE INDEX [IX_BackupHistories_Retention] ON [dbo].[BackupHistories] ([IsDeleted], [IsProtected], [RetainUntilUtc]);
GO

CREATE INDEX [IX_BackupHistories_Status_StartedAt] ON [dbo].[BackupHistories] ([Status], [BackupStartedAt]);
GO

ALTER TABLE [dbo].[BackupHistories] ADD CONSTRAINT [CK_BackupHistories_FileSizeBytes] CHECK ([FileSizeBytes] IS NULL OR [FileSizeBytes] > 0);
GO

ALTER TABLE [dbo].[BackupHistories] ADD CONSTRAINT [CK_BackupHistories_PackageFormatVersion] CHECK ([PackageFormatVersion] IS NULL OR [PackageFormatVersion] >= 1);
GO

ALTER TABLE [dbo].[BackupHistories] ADD CONSTRAINT [CK_BackupHistories_Sha256Checksum] CHECK ([Sha256Checksum] IS NULL OR (LEN([Sha256Checksum]) = 64 AND [Sha256Checksum] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9A-Fa-f]%'));
GO

ALTER TABLE [dbo].[BackupHistories] ADD CONSTRAINT [CK_BackupHistories_Status] CHECK ([Status] IS NULL OR [Status] IN ('Pending', 'InProgress', 'Completed', 'Failed', 'Cancelled', 'Interrupted'));
GO

ALTER TABLE [dbo].[BackupHistories] ADD CONSTRAINT [CK_BackupHistories_StatusSuccess] CHECK ([Status] IS NULL OR ([Status] = 'Completed' AND [IsSuccessful] = 1) OR ([Status] <> 'Completed' AND [IsSuccessful] = 0));
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261217091304_AddBackupSettingsAndHistoryUpdates', N'8.0.22');
GO

COMMIT;
GO

