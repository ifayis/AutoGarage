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
        _sql = sql ?? throw new ArgumentNullException(nameof(sql));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _encryption = encryption ?? throw new ArgumentNullException(nameof(encryption));
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _integrity = integrity ?? throw new ArgumentNullException(nameof(integrity));
        _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<BackupOperationResponse> CreatePackageAsync(
        CreateBackupRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "AutoGarage encrypted SQL backup creation requires Windows.");

        // Check this before starting SQL. Never initialize or reset keys here.
        if (!_keys.IsInitialized)
            throw new InvalidOperationException(
                "Backup recovery keys are not initialized. " +
                "Set up and securely record the recovery passphrase first.");

        var id = Guid.NewGuid();
        var path = _paths.CreateBackupPath(id);
        var packageName = $"{id:N}{BackupStorageOptions.PackageExtension}";
        var now = DateTime.UtcNow;

        var history = new BackupHistory
        {
            BackupHistoryId = id,
            BackupFileName = packageName,
            BackupType = BackupType.Manual.ToString(),
            BackupStartedAt = now,
            Status = BackupStatus.InProgress.ToString(),
            IsSuccessful = false,
            IsProtected = request.IsProtected,
            IncludesDatabase = true,
            IncludesApplicationFiles = false,
            IsEncrypted = false,
            IsVerified = false
        };

        await _catalog.UpsertAsync(history, cancellationToken);

        try
        {
            // The SQL engine owns its recovery journal. Never bypass it.
            await _sql.CreateFullBackupAsync(path, cancellationToken);
            await _sql.VerifyAsync(path, cancellationToken);

            // The encrypted scratch file is created exclusively inside the
            // pre-provisioned protected Packages directory, not system Temp.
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
                    FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    // Check the identity of the actual open file handle,
                    // not only the identity of a previous pathname lookup.
                    var openedIdentity =
                        new SqlBackupWindowsFileIdentityReader()
                            .Read(plaintext.SafeFileHandle);

                    if (openedIdentity != expectedIdentity)
                        throw new InvalidOperationException(
                            "SQL staging identity changed before encryption.");

                    await _encryption.EncryptAsync(
                        plaintext, scratch, cancellationToken);
                }

                // Confirm the file was not swapped after the read.
                inspector.RequireSameIdentity(path, expectedIdentity);

                await scratch.FlushAsync(cancellationToken);
                scratch.Flush(flushToDisk: true);
                scratch.Position = 0;

                await _storage.StoreAsync(id, scratch, cancellationToken);
            } // Encrypted scratch file disappears; plaintext .bak remains.

            // Verify the STORED package, not merely the scratch output.
            // The AEAD final record verifies that the package is complete.
            string sha256;
            long length;
            await using (var stored =
                await _storage.OpenReadAsync(id, cancellationToken))
            {
                length = stored.Length;
                sha256 = await _integrity.ComputeSha256Async(
                    stored, cancellationToken);
                stored.Position = 0;

                await _encryption.DecryptAsync(
                    stored, Stream.Null, recoveryPassphrase: null,
                    cancellationToken: cancellationToken);
            }

            // The package is verified, but plaintext cleanup and journal
            // finalization are still pending. Do not claim success.
            history.IsEncrypted = true;
            history.IsVerified = true;
            history.VerifiedAt = DateTime.UtcNow;
            history.PackageFormatVersion =
                BackupStorageOptions.PackageFormatVersion;
            history.FileSizeBytes = length;
            history.Sha256Checksum = sha256;
            history.Status = BackupStatus.InProgress.ToString();
            history.FailureCode = "StagingFinalizationPending";
            history.UpdatedAt = DateTime.UtcNow;
            await _catalog.UpsertAsync(history, cancellationToken);

            return new BackupOperationResponse
            {
                BackupHistoryId = id,
                Status = BackupStatus.InProgress,
                FailureCode = "StagingFinalizationPending"
            };
        }
        catch (Exception ex)
        {
            // Do not delete an unverified staging file or package here.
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
                await _catalog.UpsertAsync(history, CancellationToken.None);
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
        var path = Path.GetFullPath(_options.PackageDirectory);

        if (!Directory.Exists(path))
            throw new DirectoryNotFoundException(
                "Provision the protected Packages directory before backups.");

        for (DirectoryInfo? current = new DirectoryInfo(path);
             current is not null;
             current = current.Parent)
        {
            var attributes = File.GetAttributes(current.FullName);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException(
                    "Backup package storage cannot contain reparse points.");
        }

        // ACL validation/provisioning is a separate deployment prerequisite.
        // No attempt is made here to declare the ACL secure.
    }
}
