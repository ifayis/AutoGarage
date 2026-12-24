using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed class RestoreStartupGuard
{
    private readonly OfflineRestoreJournal _journal;
    private readonly SqlBackupConnectionFactory _connectionFactory;

    public RestoreStartupGuard(
        OfflineRestoreJournal journal,
        SqlBackupConnectionFactory connectionFactory)
    {
        _journal = journal
            ?? throw new ArgumentNullException(nameof(journal));

        _connectionFactory = connectionFactory
            ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public void RequireSafeApiStartup()
    {
        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") == "1")
        {
            throw new InvalidOperationException(
                "AutoGarage API cannot start while " +
                "offline restore mode is enabled.");
        }

        var record = _journal.Inspect();

        if (record is null)
        {
            return;
        }

        if (!string.Equals(
                record.TargetDatabase,
                _connectionFactory.DatabaseName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Restore journal database does not match " +
                "the configured application database.");
        }

        if (record.State != "Completed")
        {
            throw new InvalidOperationException(
                "AutoGarage startup blocked because an " +
                "unfinished database restoration requires review. " +
                $"Operation: {record.OperationId}. " +
                $"State: {record.State}.");
        }

        ValidateCompletedRecord(record);
    }

    private static void ValidateCompletedRecord(
        OfflineRestoreRecord record)
    {
        if (record.OperationId == Guid.Empty ||
            record.BackupHistoryId == Guid.Empty ||
            record.RecoveryBackupId is null ||
            record.RecoveryBackupId == Guid.Empty ||
            record.RecoveryBackupId == record.BackupHistoryId)
        {
            throw new InvalidDataException(
                "Completed restore journal contains " +
                "invalid backup identities.");
        }

        if (string.IsNullOrWhiteSpace(
                record.RecoveryPackageSha256) ||
            record.RecoveryPackageSha256.Length != 64 ||
            !record.RecoveryPackageSha256.All(Uri.IsHexDigit) ||
            record.RecoveryPackageSizeBytes is null or <= 0)
        {
            throw new InvalidDataException(
                "Completed restore journal contains " +
                "invalid recovery evidence metadata.");
        }

        if (record.CreatedAtUtc == default ||
            record.UpdatedAtUtc == default ||
            record.UpdatedAtUtc < record.CreatedAtUtc)
        {
            throw new InvalidDataException(
                "Completed restore journal contains " +
                "invalid timestamps.");
        }
    }
}