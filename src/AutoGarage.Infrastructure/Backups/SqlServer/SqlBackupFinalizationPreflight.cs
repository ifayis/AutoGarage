
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups.Security;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupFinalizationPreflight
{
    private readonly SqlBackupRecoveryJournal _journal;
    private readonly ISqlBackupTerminationGuard _terminationGuard;
    private readonly IBackupStorageService _storage;
    private readonly IBackupEncryptionService _encryption;
    private readonly BackupFileIntegrityService _integrity;
    private readonly SqlBackupSecureFileInspector _inspector;

    internal SqlBackupFinalizationPreflight(
        SqlBackupRecoveryJournal journal,
        ISqlBackupTerminationGuard terminationGuard,
        IBackupStorageService storage,
        IBackupEncryptionService encryption,
        BackupFileIntegrityService integrity,
        string stagingDirectory)
    {
        _journal = journal;
        _terminationGuard = terminationGuard;
        _storage = storage;
        _encryption = encryption;
        _integrity = integrity;
        _inspector = new SqlBackupSecureFileInspector(
            stagingDirectory);
    }

    internal async Task<Guid> VerifyAsync(
        Guid backupId,
        string expectedChecksum,
        string backupPath,
        CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
            throw new ArgumentException(
                "Backup ID cannot be empty.", nameof(backupId));

        if (string.IsNullOrWhiteSpace(expectedChecksum) ||
            expectedChecksum.Length != 64)
            throw new ArgumentException(
                "A valid package checksum is required.",
                nameof(expectedChecksum));

        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var records = _journal.Inspect();

        var matches = records.Where(x =>
            string.Equals(
                x.BackupFileName,
                $"{backupId:N}.bak",
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != SqlBackupJournalState.Completed)
            throw new InvalidOperationException(
                "Exactly one completed SQL backup journal " +
                "record is required.");

        var operationId = matches[0].OperationId;

        var identity =
            _journal.ReadExecutionIdentity(operationId);

        if (identity is null)
            throw new InvalidOperationException(
                "SQL execution identity is missing.");

        var result =
            await _terminationGuard.ConfirmTerminationAsync(
                identity.ToSqlIdentity());

        if (result.Status !=
            SqlBackupTerminationStatus.Confirmed)
            throw new InvalidOperationException(
                "SQL backup termination is not confirmed.");

        var fileIdentity = _inspector.Inspect(backupPath);

        await using (var package =
            await _storage.OpenReadAsync(
                backupId, cancellationToken))
        {
            var valid = await _integrity.VerifySha256Async(
                package,
                expectedChecksum,
                cancellationToken);

            if (!valid)
                throw new InvalidDataException(
                    "Stored encrypted package checksum mismatch.");
        }

        await using (var package =
            await _storage.OpenReadAsync(
                backupId, cancellationToken))
        {
            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                recoveryPassphrase: null,
                cancellationToken: cancellationToken);
        }

        _inspector.RequireSameIdentity(
            backupPath,
            fileIdentity);

        return operationId;
    }
}
