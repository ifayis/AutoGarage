
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;

namespace AutoGarage.Infrastructure.Backups;

public sealed class BackupPackageCreationService
{
    private readonly ISqlServerBackupService _sql;
    private readonly SqlBackupPathValidator _paths;
    private readonly IBackupEncryptionService _encryption;
    private readonly IBackupStorageService _storage;
    private readonly IBackupCatalogService _catalog;
    private readonly BackupFileIntegrityService _integrity;
    private readonly BackupRecoveryKeyService _keys;
    private readonly BackupStorageOptions _options;

    public BackupPackageCreationService(
        ISqlServerBackupService sql,
        SqlBackupPathValidator paths,
        IBackupEncryptionService encryption,
        IBackupStorageService storage,
        IBackupCatalogService catalog,
        BackupFileIntegrityService integrity,
        BackupRecoveryKeyService keys,
        BackupStorageOptions options)
    {
        _sql = sql
            ?? throw new ArgumentNullException(nameof(sql));

        _paths = paths
            ?? throw new ArgumentNullException(nameof(paths));

        _encryption = encryption
            ?? throw new ArgumentNullException(nameof(encryption));

        _storage = storage
            ?? throw new ArgumentNullException(nameof(storage));

        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));

        _integrity = integrity
            ?? throw new ArgumentNullException(nameof(integrity));

        _keys = keys
            ?? throw new ArgumentNullException(nameof(keys));

        _options = options
            ?? throw new ArgumentNullException(nameof(options));
    }


    public Task<BackupOperationResponse> CreatePackageAsync(
        CreateBackupRequest request,
        CancellationToken cancellationToken = default)
    {
        return CreatePackageAsync(
            request,
            Guid.NewGuid(),
            BackupType.Manual,
            cancellationToken);
    }

    internal Task<BackupOperationResponse> CreatePackageAsync(
        CreateBackupRequest request,
        Guid backupHistoryId,
        CancellationToken cancellationToken = default)
    {
        return CreatePackageAsync(
            request,
            backupHistoryId,
            BackupType.Manual,
            cancellationToken);
    }

    internal async Task<BackupOperationResponse> CreatePackageAsync(
        CreateBackupRequest request,
        Guid backupHistoryId,
        BackupType backupType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (backupHistoryId == Guid.Empty)
        {
            throw new ArgumentException(
                "Backup history ID cannot be empty.",
                nameof(backupHistoryId));
        }

        if (backupType is not (
            BackupType.Manual or
            BackupType.Automatic or
            BackupType.PreRestore))
        {
            throw new ArgumentOutOfRangeException(
                nameof(backupType),
                "Unsupported backup creation type.");
        }

        if (backupType == BackupType.PreRestore)
        {
            if (!request.IsProtected)
            {
                throw new InvalidOperationException(
                    "Pre-restore recovery backups must be protected.");
            }

            if (Environment.GetEnvironmentVariable(
                    "AUTOGARAGE_OFFLINE_RESTORE_MODE") != "1")
            {
                throw new InvalidOperationException(
                    "Pre-restore backup creation requires " +
                    "offline restore mode.");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "AutoGarage encrypted SQL backup creation requires Windows.");
        }

        if (!_keys.IsInitialized)
        {
            throw new InvalidOperationException(
                "Backup recovery keys are not initialized. " +
                "Set up and securely record the recovery passphrase first.");
        }

        var existingHistory = await _catalog.GetByIdAsync(
            backupHistoryId,
            cancellationToken);

        if (existingHistory is not null)
        {
            throw new InvalidOperationException(
                "The supplied backup ID already exists in the catalog.");
        }

        var expectedPackagePath = Path.Combine(
            _options.PackageDirectory,
            $"{backupHistoryId:N}{BackupStorageOptions.PackageExtension}");

        if (Path.Exists(expectedPackagePath))
        {
            throw new IOException(
                "A backup package already exists for the supplied ID.");
        }

        var id = backupHistoryId;
        var path = _paths.CreateBackupPath(id);

        var packageName =
            $"{id:N}{BackupStorageOptions.PackageExtension}";

        var now = DateTime.UtcNow;

        var history = new BackupHistory
        {
            BackupHistoryId = id,
            BackupFileName = packageName,
            BackupType = backupType.ToString(),
            BackupStartedAt = now,
            Status = BackupStatus.InProgress.ToString(),
            IsSuccessful = false,
            IsProtected = request.IsProtected,
            IncludesDatabase = true,
            IncludesApplicationFiles = false,
            IsEncrypted = false,
            IsVerified = false
        };

        await _catalog.UpsertAsync(
            history,
            cancellationToken);

        try
        {
            await _sql.CreateFullBackupAsync(
                path,
                cancellationToken);

            await _sql.VerifyAsync(
                path,
                cancellationToken);

            RequireProtectedPackageDirectory();

            var inspector = new SqlBackupSecureFileInspector(
                _options.SqlStagingDirectory);

            var expectedIdentity = inspector.Inspect(path);

            var encryptedScratchPath = Path.Combine(
                _options.PackageDirectory,
                $".{Guid.NewGuid():N}.partial");

            await using (var scratch = new FileStream(
                encryptedScratchPath,
                FileMode.CreateNew,
                FileAccess.ReadWrite,
                FileShare.None,
                BackupStorageOptions.BufferSize,
                FileOptions.Asynchronous | FileOptions.DeleteOnClose))
            {
                await using (var plaintext = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    BackupStorageOptions.BufferSize,
                    FileOptions.Asynchronous |
                    FileOptions.SequentialScan))
                {
                    var openedIdentity =
                        new SqlBackupWindowsFileIdentityReader()
                            .Read(plaintext.SafeFileHandle);

                    if (openedIdentity != expectedIdentity)
                    {
                        throw new InvalidOperationException(
                            "SQL staging identity changed before encryption.");
                    }

                    await _encryption.EncryptAsync(
                        plaintext,
                        scratch,
                        cancellationToken);
                }

                inspector.RequireSameIdentity(
                    path,
                    expectedIdentity);

                await scratch.FlushAsync(cancellationToken);
                scratch.Flush(flushToDisk: true);

                scratch.Position = 0;

                await _storage.StoreAsync(
                    id,
                    scratch,
                    cancellationToken);
            }

            string sha256;
            long length;

            await using (var stored =
                await _storage.OpenReadAsync(
                    id,
                    cancellationToken))
            {
                length = stored.Length;

                sha256 = await _integrity.ComputeSha256Async(
                    stored,
                    cancellationToken);

                stored.Position = 0;

                await _encryption.DecryptAsync(
                    stored,
                    Stream.Null,
                    recoveryPassphrase: null,
                    cancellationToken: cancellationToken);
            }

            history.IsEncrypted = true;
            history.IsVerified = true;
            history.VerifiedAt = DateTime.UtcNow;

            history.PackageFormatVersion =
                BackupStorageOptions.PackageFormatVersion;

            history.FileSizeBytes = length;
            history.Sha256Checksum = sha256;

            history.Status =
                BackupStatus.InProgress.ToString();

            history.FailureCode =
                "StagingFinalizationPending";

            history.UpdatedAt = DateTime.UtcNow;

            await _catalog.UpsertAsync(
                history,
                cancellationToken);

            return new BackupOperationResponse
            {
                BackupHistoryId = id,
                Status = BackupStatus.InProgress,
                FailureCode = "StagingFinalizationPending"
            };
        }
        catch (Exception ex)
        {
            history.IsSuccessful = false;

            history.Status = ex is OperationCanceledException
                ? BackupStatus.Cancelled.ToString()
                : BackupStatus.Failed.ToString();

            history.FailureCode = ex is OperationCanceledException
                ? "Cancelled"
                : "BackupCreationFailed";

            history.ErrorMessage = ex.GetType().Name;
            history.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _catalog.UpsertAsync(
                    history,
                    CancellationToken.None);
            }
            catch (Exception persistenceError)
            {
                ex.Data["BackupHistoryWriteError"] =
                    persistenceError.GetType().Name;
            }

            throw;
        }
    }

    private void RequireProtectedPackageDirectory()
    {
        var path = Path.GetFullPath(
            _options.PackageDirectory);

        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException(
                "Provision the protected Packages directory before backups.");
        }

        for (DirectoryInfo? current = new DirectoryInfo(path);
             current is not null;
             current = current.Parent)
        {
            var attributes =
                File.GetAttributes(current.FullName);

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Backup package storage cannot contain reparse points.");
            }
        }
    }
}
