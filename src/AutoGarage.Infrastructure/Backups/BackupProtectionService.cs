using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.Retention;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Backups;

internal sealed class BackupProtectionService
    : IBackupProtectionService
{
    private readonly AutoGarageDbContext _context;

    private readonly IBackupHistoryQueryService _history;

    private readonly BackupRetentionExecutor _retention;

    private readonly BackupRetentionQuarantinePaths
        _quarantinePaths;

    private readonly OfflineRestoreJournal _restoreJournal;

    public BackupProtectionService(
        AutoGarageDbContext context,
        IBackupHistoryQueryService history,
        BackupRetentionExecutor retention,
        BackupRetentionQuarantinePaths quarantinePaths,
        OfflineRestoreJournal restoreJournal)
    {
        _context = context
            ?? throw new ArgumentNullException(nameof(context));

        _history = history
            ?? throw new ArgumentNullException(nameof(history));

        _retention = retention
            ?? throw new ArgumentNullException(nameof(retention));

        _quarantinePaths = quarantinePaths
            ?? throw new ArgumentNullException(
                nameof(quarantinePaths));

        _restoreJournal = restoreJournal
            ?? throw new ArgumentNullException(
                nameof(restoreJournal));
    }

    public async Task<BackupHistoryResponse?> SetProtectionAsync(
        Guid backupHistoryId,
        bool isProtected,
        long administratorId,
        CancellationToken cancellationToken = default)
    {
        BackupValidation.RequireBackupId(backupHistoryId);

        if (administratorId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(administratorId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Backup protection requires Windows.");
        }

        using var operationLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var history = await _context.BackupHistories
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.BackupHistoryId == backupHistoryId &&
                     !x.IsDeleted,
                cancellationToken);

        if (history is null)
        {
            return null;
        }

        if (history.IsProtected == isProtected)
        {
            return await _history.GetDetailsAsync(
                backupHistoryId,
                cancellationToken);
        }

        if (history.Status != BackupStatus.Completed.ToString() ||
            !history.IsSuccessful ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            history.BackupCompletedAt is null ||
            history.FileSizeBytes is null or <= 0 ||
            history.FailureCode is not null ||
            string.IsNullOrWhiteSpace(history.Sha256Checksum) ||
            history.Sha256Checksum.Length != 64 ||
            !history.Sha256Checksum.All(Uri.IsHexDigit))
        {
            throw new BackupProtectionConflictException(
                "Only completed, encrypted and verified " +
                "database backups are eligible for " +
                "protection changes.");
        }

        if (_restoreJournal.Inspect() is not null)
        {
            throw new BackupProtectionConflictException(
                "An existing restore journal requires review " +
                "before changing backup protection.");
        }

        if (!isProtected)
        {
            if (history.BackupType !=
                BackupType.Manual.ToString())
            {
                throw new BackupProtectionConflictException(
                    "Manual protection removal is unavailable " +
                    "for this backup type.");
            }

            if (_restoreJournal.IsRecoveryBackupReferenced(
                    backupHistoryId))
            {
                throw new BackupProtectionConflictException(
                    "A recorded recovery backup must " +
                    "remain protected.");
            }
        }

        var retentionBlockReason =
            await _retention.GetRetentionBlockReasonUnderLockAsync(
                cancellationToken);

        if (retentionBlockReason is not null)
        {
            throw new BackupProtectionConflictException(
                "An unresolved retention operation " +
                "requires review.");
        }

        var quarantinePath =
            _quarantinePaths.GetQuarantinePath(
                backupHistoryId);

        var quarantineDirectory =
            Path.GetDirectoryName(quarantinePath)
            ?? throw new InvalidOperationException(
                "Invalid retention quarantine directory.");

        if (Directory.EnumerateFileSystemEntries(
                quarantineDirectory,
                "*",
                SearchOption.TopDirectoryOnly).Any())
        {
            throw new BackupProtectionConflictException(
                "Retention quarantine requires inspection " +
                "before changing backup protection.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        var now = DateTime.UtcNow;

        var completedStatus =
            BackupStatus.Completed.ToString();

        var affectedRows = await _context.BackupHistories
            .Where(x =>
                x.BackupHistoryId == backupHistoryId &&
                !x.IsDeleted &&
                x.IsProtected == history.IsProtected &&
                x.BackupType == history.BackupType &&
                x.Status == completedStatus &&
                x.IsSuccessful &&
                x.IsEncrypted &&
                x.IsVerified &&
                x.IncludesDatabase &&
                x.BackupCompletedAt == history.BackupCompletedAt &&
                x.FileSizeBytes == history.FileSizeBytes &&
                x.Sha256Checksum == history.Sha256Checksum &&
                x.FailureCode == null &&
                x.UpdatedAt == history.UpdatedAt)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.IsProtected,
                        isProtected)
                    .SetProperty(
                        x => x.UpdatedAt,
                        (DateTime?)now)
                    .SetProperty(
                        x => x.UpdatedBy,
                        (long?)administratorId),
                cancellationToken);

        if (affectedRows != 1)
        {
            throw new BackupProtectionConflictException(
                "The backup changed during the protection " +
                "operation. Refresh the backup history.");
        }

        var updated = await _history.GetDetailsAsync(
            backupHistoryId,
            CancellationToken.None);

        if (updated is null ||
            updated.IsProtected != isProtected)
        {
            throw new InvalidOperationException(
                "The updated backup protection state " +
                "could not be confirmed.");
        }

        return updated;
    }
}