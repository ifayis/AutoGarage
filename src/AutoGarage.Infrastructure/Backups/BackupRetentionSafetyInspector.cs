
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups;

internal sealed record BackupRetentionInspectionResult(
    Guid BackupHistoryId,
    bool Passed,
    string Reason);

internal sealed class BackupRetentionSafetyInspector
{
    private readonly IBackupRetentionPreviewService _preview;
    private readonly IBackupCatalogService _catalog;
    private readonly IBackupStorageService _storage;
    private readonly BackupFileIntegrityService _integrity;
    private readonly SqlBackupPathValidator _paths;
    private readonly SqlBackupConnectionFactory _connectionFactory;
    private readonly IBackupEncryptionService _encryption;

    public BackupRetentionSafetyInspector(
        IBackupRetentionPreviewService preview,
        IBackupCatalogService catalog,
        IBackupStorageService storage,
        BackupFileIntegrityService integrity,
        SqlBackupPathValidator paths,
        SqlBackupConnectionFactory connectionFactory,
        IBackupEncryptionService encryption)
    {
        _preview = preview ??
            throw new ArgumentNullException(nameof(preview));
        _catalog = catalog ??
            throw new ArgumentNullException(nameof(catalog));
        _storage = storage ??
            throw new ArgumentNullException(nameof(storage));
        _integrity = integrity ??
            throw new ArgumentNullException(nameof(integrity));
        _paths = paths ??
            throw new ArgumentNullException(nameof(paths));
        _connectionFactory = connectionFactory ??
            throw new ArgumentNullException(nameof(connectionFactory));
        _encryption = encryption
            ?? throw new ArgumentNullException(nameof(encryption));
    }


    public async Task<BackupRetentionInspectionResult> InspectAsync(
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        return await InspectUnderLockAsync(
            backupId,
            cancellationToken);
    }

    internal async Task<BackupRetentionInspectionResult>
        InspectUnderLockAsync(
            Guid backupId,
            CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var recovery =
            SqlBackupProductionRecovery.Create(
                _paths,
                _connectionFactory);
        var records = recovery.Journal.Inspect();

        if (records.Any(x =>
            x.State != SqlBackupJournalState.Finalized &&
            x.State != SqlBackupJournalState.Resolved))
        {
            return Blocked(
                backupId,
                "An unresolved backup operation exists.");
        }

        var preview = await _preview.GetPreviewAsync(
            cancellationToken);


        var allHistories = await _catalog.GetAllAsync(
            cancellationToken);

        var incompleteOperations = allHistories.Where(x =>
            x.Status == BackupStatus.InProgress.ToString() ||
            x.FailureCode == "StagingFinalizationPending")
            .ToArray();

        if (incompleteOperations.Length != 0)
        {
            return Blocked(
                backupId,
                "Incomplete backup catalog operations exist. " +
                "Retention cleanup is not permitted.");
        }


        var candidate = preview.SingleOrDefault(x =>
            x.BackupHistoryId == backupId);

        if (candidate is null ||
            candidate.Decision != "PotentialCandidate")
        {
            return Blocked(
                backupId,
                "Backup is not a retention candidate.");
        }

        var history = await _catalog.GetByIdAsync(
            backupId,
            cancellationToken);

        if (history is null ||
            history.IsDeleted ||
            history.IsProtected ||
            history.Status != BackupStatus.Completed.ToString() ||
            !history.IsSuccessful ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            history.BackupCompletedAt is null ||
            history.FileSizeBytes is null ||
            history.FileSizeBytes <= 0 ||
            !string.IsNullOrEmpty(history.FailureCode) ||
            string.IsNullOrWhiteSpace(history.Sha256Checksum))
        {
            return Blocked(
                backupId,
                "Catalog metadata is incomplete or protected.");
        }

        var expectedPackageName = $"{backupId:N}.agbackup";
        var expectedSqlBackupName = $"{backupId:N}.bak";

        if (!string.Equals(
            history.BackupFileName,
            expectedPackageName,
            StringComparison.OrdinalIgnoreCase))
        {
            return Blocked(
                backupId,
                "Package filename does not match backup identity.");
        }

        var matchingJournals = records.Where(x =>
            string.Equals(
                x.BackupFileName,
                expectedSqlBackupName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
      
        if (matchingJournals.Length != 1 ||
            matchingJournals[0].State != SqlBackupJournalState.Finalized ||
            !string.Equals(
                matchingJournals[0].DatabaseName,
                _connectionFactory.DatabaseName,
                StringComparison.OrdinalIgnoreCase))
        {
            return Blocked(
                backupId,
                "Finalized recovery journal does not match.");
        }
        await using var package = await _storage.OpenReadAsync(
            backupId,
            cancellationToken);

        if (package.Length != history.FileSizeBytes.Value)
        {
            return Blocked(
                backupId,
                "Encrypted package size differs from catalog.");
        }

        var actualChecksum = await _integrity.ComputeSha256Async(
            package,
            cancellationToken);

        if (!string.Equals(
            actualChecksum,
            history.Sha256Checksum,
            StringComparison.OrdinalIgnoreCase))
        {
            return Blocked(
                backupId,
                "Encrypted package checksum differs from catalog.");
        }


        if (!package.CanSeek)
        {
            return Blocked(
                backupId,
                "Encrypted package stream is not seekable.");
        }

        package.Position = 0;

        try
        {
            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                recoveryPassphrase: null,
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (
            ex is System.Security.Cryptography.CryptographicException ||
            ex is InvalidDataException ||
            ex is IOException)
        {
            return Blocked(
                backupId,
                "Encrypted package authentication failed.");
        }

        return new BackupRetentionInspectionResult(
            backupId,
            true,
            "Read-only checks passed. Deletion is not authorized.");
    }

    private static BackupRetentionInspectionResult Blocked(
        Guid id,
        string reason)
    {
        return new BackupRetentionInspectionResult(
            id,
            false,
            reason);
    }
}
