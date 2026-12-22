
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.SqlServer;
using System.Security.Cryptography;

namespace AutoGarage.Infrastructure.Backups;

public sealed class BackupOfflineRestorePreparationService
{
    private readonly BackupRestorePreflightService _preflight;
    private readonly IBackupStorageService _storage;
    private readonly IBackupEncryptionService _encryption;
    private readonly ISqlServerBackupService _sql;
    private readonly SqlBackupPathValidator _paths;
    private readonly SqlBackupConnectionFactory _connectionFactory;
    private readonly OfflineRestoreJournal _journal;
    private readonly IBackupCreationWorkflow _backupCreation;
    private readonly IBackupCatalogService _catalog;

    public BackupOfflineRestorePreparationService(
        BackupRestorePreflightService preflight,
        IBackupStorageService storage,
        IBackupEncryptionService encryption,
        ISqlServerBackupService sql,
        SqlBackupPathValidator paths,
        SqlBackupConnectionFactory connectionFactory,
        OfflineRestoreJournal journal,
        IBackupCreationWorkflow backupCreation,
        IBackupCatalogService catalog)
    {
        _preflight = preflight;
        _storage = storage;
        _encryption = encryption;
        _sql = sql;
        _paths = paths;
        _connectionFactory = connectionFactory;
        _journal = journal;
        _backupCreation = backupCreation
            ?? throw new ArgumentNullException(nameof(backupCreation));
        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));
    }

    public async Task ExecuteOfflineAsync(
        Guid backupId,
        RestoreBackupRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "Offline restoration requires Windows.");

        if (Environment.GetEnvironmentVariable(
            "AUTOGARAGE_OFFLINE_RESTORE_MODE") != "1")
        {
            throw new InvalidOperationException(
                "Offline restore mode is not enabled.");
        }

        await _preflight.ValidateAsync(
            backupId,
            request,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        var operation = _journal.Begin(
            backupId,
            _connectionFactory.DatabaseName);

        var plaintextPath = _paths.ValidateForCreation(
            _paths.CreateBackupPath(backupId));

        var executing = false;

        try
        {
            await using (var source =
                await _storage.OpenReadAsync(
                    backupId,
                    cancellationToken))
            {
                await using var destination = new FileStream(
                    plaintextPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    BackupStorageOptions.BufferSize,
                    FileOptions.Asynchronous |
                    FileOptions.SequentialScan);

                await CreateRecoveryBackupAsync(
                    operation.OperationId,
                    cancellationToken);

                await _encryption.DecryptAsync(
                    source,
                    destination,
                    request.RecoveryPassphrase,
                    cancellationToken);

                await destination.FlushAsync(cancellationToken);
                destination.Flush(flushToDisk: true);
            }


            await using (var protectedBackup = new FileStream(
                plaintextPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                BackupStorageOptions.BufferSize,
                FileOptions.Asynchronous |
                FileOptions.SequentialScan))
            {
                if (protectedBackup.Length == 0)
                {
                    throw new InvalidDataException(
                        "Decrypted SQL backup is empty.");
                }

                await _sql.VerifyAsync(
                    plaintextPath,
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                _journal.MarkExecuting(operation.OperationId);

                executing = true;

                await _sql.RestoreAsync(
                    plaintextPath,
                    CancellationToken.None);
            }

            File.Delete(plaintextPath);

            _journal.MarkCompleted(operation.OperationId);
        }
        catch
        {
            _journal.MarkRequiresReview(
                operation.OperationId,
                executing ? "Executing" : "Preparing");

            throw;
        }
    }

    private async Task CreateRecoveryBackupAsync(
    Guid operationId,
    CancellationToken cancellationToken)
    {
        var result = await _backupCreation.CreateAsync(
            new CreateBackupRequest
            {
                IsProtected = true
            },
            cancellationToken);

        if (result.BackupHistoryId == Guid.Empty ||
            result.Status != BackupStatus.Completed ||
            result.FailureCode is not null)
        {
            throw new InvalidOperationException(
                "Pre-restore recovery backup did not complete.");
        }

        var history = await _catalog.GetByIdAsync(
            result.BackupHistoryId,
            cancellationToken);

        if (history is null ||
            history.IsDeleted ||
            !history.IsSuccessful ||
            !history.IsProtected ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            history.Status != BackupStatus.Completed.ToString() ||
            history.FailureCode is not null ||
            history.FileSizeBytes is null or <= 0 ||
            string.IsNullOrWhiteSpace(history.Sha256Checksum))
        {
            throw new InvalidOperationException(
                "Recovery backup catalog verification failed.");
        }

        var expectedName =
            $"{result.BackupHistoryId:N}" +
            BackupStorageOptions.PackageExtension;

        if (!string.Equals(
            history.BackupFileName,
            expectedName,
            StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Recovery backup filename mismatch.");
        }

        await using var package = await _storage.OpenReadAsync(
            result.BackupHistoryId,
            cancellationToken);

        if (!package.CanRead)
        {
            throw new InvalidDataException(
                "Recovery package cannot be read.");
        }

        var digest = await SHA256.HashDataAsync(
            package,
            cancellationToken);

        var actualSha256 = Convert.ToHexString(digest);

        if (!string.Equals(
            actualSha256,
            history.Sha256Checksum,
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Recovery package SHA-256 mismatch.");
        }

        if (!package.CanSeek ||
            package.Length != history.FileSizeBytes.Value)
        {
            throw new InvalidDataException(
                "Recovery package size mismatch.");
        }

        _journal.RecordRecoveryBackup(
            operationId,
            result.BackupHistoryId,
            actualSha256,
            history.FileSizeBytes.Value);
    }

}