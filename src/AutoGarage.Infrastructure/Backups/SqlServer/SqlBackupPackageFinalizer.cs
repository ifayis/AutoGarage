using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupPackageFinalizer
{
    private readonly string _expectedDatabase;
    private readonly SqlBackupRecoveryJournal _journal;
    private readonly ISqlBackupTerminationGuard _terminationGuard;
    private readonly IBackupCatalogService _catalog;
    private readonly IBackupStorageService _storage;
    private readonly IBackupEncryptionService _encryption;
    private readonly BackupFileIntegrityService _integrity;
    private readonly SqlBackupPathValidator _paths;
    private readonly SqlBackupSecureFileInspector _inspector;
    private readonly SqlBackupHandleBoundDeletion _deletion;
    private readonly SqlBackupRecoveryGate _recoveryGate;
    private readonly SqlStagingRecoveryInspector _stagingInspector;
    private readonly BackupStorageOptions _options;

    internal SqlBackupPackageFinalizer(
        SqlBackupRecoveryJournal journal,
        ISqlBackupTerminationGuard terminationGuard,
        IBackupCatalogService catalog,
        IBackupStorageService storage,
        IBackupEncryptionService encryption,
        BackupFileIntegrityService integrity,
        SqlBackupPathValidator paths,
        BackupStorageOptions options,
        SqlBackupConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _expectedDatabase = connectionFactory.DatabaseName;
        _journal = journal ?? throw new ArgumentNullException(nameof(journal));
        _terminationGuard = terminationGuard ?? throw new ArgumentNullException(nameof(terminationGuard));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _encryption = encryption ?? throw new ArgumentNullException(nameof(encryption));
        _integrity = integrity ?? throw new ArgumentNullException(nameof(integrity));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        _inspector = new SqlBackupSecureFileInspector(options.SqlStagingDirectory);
        _deletion = new SqlBackupHandleBoundDeletion(options.SqlStagingDirectory);
        _stagingInspector = new SqlStagingRecoveryInspector(options.SqlStagingDirectory);
        _recoveryGate = new SqlBackupRecoveryGate(_journal, _stagingInspector);
    }

    private string RequireDatabaseIdentity(string? journalDatabase, string? catalogDatabase)
    {
        if (string.IsNullOrWhiteSpace(journalDatabase) ||
            journalDatabase.Length > 128 ||
            !string.Equals(journalDatabase, _expectedDatabase, StringComparison.Ordinal) ||
            (catalogDatabase is not null &&
             !string.Equals(catalogDatabase, journalDatabase, StringComparison.Ordinal)))
        {
            throw new InvalidDataException("Backup database identity is missing or inconsistent.");
        }

        return journalDatabase;
    }

    internal async Task FinalizeAsync(
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
            throw new ArgumentException("Backup ID cannot be empty.", nameof(backupId));

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("SQL finalization requires Windows.");

        using var mutex = await SqlBackupCrossProcessLock.AcquireAsync(cancellationToken);

        var history = await _catalog.GetByIdAsync(backupId, cancellationToken)
            ?? throw new InvalidOperationException("Backup history record is missing.");

        var expectedPackageName = $"{backupId:N}{BackupStorageOptions.PackageExtension}";
        if (history.IsDeleted ||
            history.IsSuccessful ||
            history.Status != BackupStatus.InProgress.ToString() ||
            history.FailureCode != "StagingFinalizationPending" ||
            history.BackupFileName != expectedPackageName ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            history.FileSizeBytes is null or <= 0 ||
            string.IsNullOrEmpty(history.Sha256Checksum) ||
            history.Sha256Checksum.Length != 64)
        {
            throw new InvalidOperationException(
                "Backup history is not eligible for secure finalization.");
        }

        var backupPath = _paths.CreateBackupPath(backupId);
        var fileName = Path.GetFileName(backupPath);

        var records = _journal.Inspect();
        var matches = records.Where(x =>
            string.Equals(x.BackupFileName, fileName,
                StringComparison.OrdinalIgnoreCase)).ToArray();

        if (matches.Length != 1 ||
            matches[0].State != SqlBackupJournalState.Completed ||
            records.Any(x => x.State is
                SqlBackupJournalState.Pending or
                SqlBackupJournalState.Recovering or
                SqlBackupJournalState.Finalizing))
            throw new InvalidOperationException(
                "Completed journal ownership is missing, ambiguous, or blocked.");

        var verifiedDatabase = RequireDatabaseIdentity(
            matches[0].DatabaseName, history.DatabaseName);
        var operationId = matches[0].OperationId;
        var execution = _journal.ReadExecutionIdentity(operationId)
            ?? throw new InvalidOperationException(
                "Persisted SQL execution identity is missing.");

        var status = await _terminationGuard.ConfirmTerminationAsync(
            execution.ToSqlIdentity());

        if (status.Status != SqlBackupTerminationStatus.Confirmed)
            throw new InvalidOperationException(
                $"SQL termination is not independently confirmed: {status.Status}");

        var expectedIdentity = _inspector.Inspect(backupPath);

        await using (var package = await _storage.OpenReadAsync(
            backupId, cancellationToken))
        {
            if (!package.CanSeek ||
                package.Length != history.FileSizeBytes.Value ||
                !await _integrity.VerifySha256Async(
                    package, history.Sha256Checksum, cancellationToken))
                throw new InvalidDataException(
                    "Stored encrypted package metadata or checksum mismatch.");
        }

        await using (var package = await _storage.OpenReadAsync(
            backupId, cancellationToken))
        {
            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                recoveryPassphrase: null,
                cancellationToken: cancellationToken);
        }

        _inspector.RequireSameIdentity(backupPath, expectedIdentity);
        cancellationToken.ThrowIfCancellationRequested();

        _journal.MarkFinalizing(operationId);

        _deletion.DeleteVerified(backupPath, expectedIdentity);

        try
        {
            File.GetAttributes(backupPath);
            throw new IOException(
                "Plaintext staging file still exists after handle-bound cleanup.");
        }
        catch (FileNotFoundException)
        {
        }

        _journal.MarkFinalized(operationId);

        history.DatabaseName = verifiedDatabase;
        history.IsSuccessful = true;
        history.Status = BackupStatus.Completed.ToString();
        history.FailureCode = null;
        history.BackupCompletedAt = DateTime.UtcNow;
        history.UpdatedAt = DateTime.UtcNow;
        await _catalog.UpsertAsync(history, CancellationToken.None);
    }
    internal async Task ResolveFailedPackageCreationAsync(
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        const string testRoot = @"C:\AutoGarage-RestoreTestStorage";
        const string testDatabase = "AutoGarage_RestoreTests";

        var expectedBackupId = Guid.Parse(
            "e46ee002-4ef9-4fde-a7c6-10160db7eb90");

        var expectedOperationId = Guid.Parse(
            "22d1e63e-2eb5-4bac-9917-11d538f34900");

        if (!OperatingSystem.IsWindows() ||
            Environment.GetEnvironmentVariable(
                "ASPNETCORE_ENVIRONMENT") != "Development" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1" ||
            backupId != expectedBackupId ||
            !string.Equals(
                Path.TrimEndingDirectorySeparator(
                    Path.GetFullPath(_options.RootDirectory)),
                testRoot,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Isolated cleanup authorization failed.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var mutex = await SqlBackupCrossProcessLock
            .AcquireAsync(cancellationToken);

        var history = await _catalog.GetByIdAsync(
            backupId, cancellationToken)
            ?? throw new InvalidOperationException(
                "Failed backup catalog entry is missing.");

        if (history.IsDeleted ||
            history.BackupHistoryId != backupId ||
            history.Status != BackupStatus.Failed.ToString() ||
            history.IsSuccessful ||
            history.IsEncrypted ||
            history.IsVerified ||
            history.FailureCode != "BackupCreationFailed" ||
            history.ErrorMessage !=
                nameof(DirectoryNotFoundException) ||
            !history.IncludesDatabase ||
            !string.Equals(
                history.BackupFileName,
                $"{backupId:N}{BackupStorageOptions.PackageExtension}",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Catalog entry is not eligible for cleanup.");
        }

        var backupPath = _paths.CreateBackupPath(backupId);
        var backupName = Path.GetFileName(backupPath);

        var packagePath = Path.Combine(
            _options.PackageDirectory,
            $"{backupId:N}{BackupStorageOptions.PackageExtension}");

        if (!Directory.Exists(_options.PackageDirectory))
            throw new DirectoryNotFoundException(
                "Protected Packages directory is missing.");

        if (File.Exists(packagePath))
            throw new InvalidOperationException(
                "An encrypted package exists; cleanup denied.");

        var records = _journal.Inspect();

        var matching = records
            .Where(x => x.OperationId == expectedOperationId)
            .ToArray();

        if (matching.Length != 1 ||
            matching[0].DatabaseName != testDatabase ||
            !string.Equals(
                matching[0].BackupFileName,
                backupName,
                StringComparison.OrdinalIgnoreCase) ||
            (matching[0].State != SqlBackupJournalState.Completed &&
             matching[0].State != SqlBackupJournalState.Recovering) ||
            records.Any(x =>
                x.OperationId != expectedOperationId &&
                x.State is
                    SqlBackupJournalState.Pending or
                    SqlBackupJournalState.Completed or
                    SqlBackupJournalState.Recovering or
                    SqlBackupJournalState.Finalizing))
        {
            throw new InvalidOperationException(
                "Recovery journal does not match the failed operation.");
        }

        var execution = _journal.ReadExecutionIdentity(
            expectedOperationId)
            ?? throw new InvalidOperationException(
                "Persisted SQL execution identity is missing.");

        var termination = await _terminationGuard
            .ConfirmTerminationAsync(execution.ToSqlIdentity());

        if (termination.Status !=
            SqlBackupTerminationStatus.Confirmed)
        {
            throw new InvalidOperationException(
                "Independent SQL termination confirmation failed.");
        }

        var staging = _stagingInspector.Inspect();

        if (staging.Entries.Any(x =>
            x.Kind != SqlStagingEntryKind.CandidateBackup ||
            !string.Equals(
                x.Name,
                backupName,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Unexpected staging files detected.");
        }

        var matches = staging.Entries
            .Where(x => string.Equals(
                x.Name,
                backupName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (matching[0].State == SqlBackupJournalState.Completed)
        {
            if (matches.Length != 1)
                throw new InvalidOperationException(
                    "Completed operation requires its plaintext backup.");

            var identity = _inspector.Inspect(backupPath);

            cancellationToken.ThrowIfCancellationRequested();

            _journal.MarkFailedCompletedAsRecovering(
                expectedOperationId);

            _deletion.DeleteVerified(backupPath, identity);
        }
        else if (matches.Length == 1)
        {
            var identity = _inspector.Inspect(backupPath);

            cancellationToken.ThrowIfCancellationRequested();

            _deletion.DeleteVerified(backupPath, identity);
        }

        try
        {
            File.GetAttributes(backupPath);
            throw new IOException(
                "Plaintext staging file remains after cleanup.");
        }
        catch (FileNotFoundException)
        {
        }

        _journal.MarkResolved(expectedOperationId);
    }

    internal async Task ReconcileFinalizedAsync(
        Guid backupId,
        CancellationToken cancellationToken = default)
    {
        if (backupId == Guid.Empty)
            throw new ArgumentException(
                "Backup ID cannot be empty.",
                nameof(backupId));

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "Backup reconciliation requires Windows.");

        cancellationToken.ThrowIfCancellationRequested();

        using var mutex =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        _recoveryGate.RequireSafeToStart();

        var history = await _catalog.GetByIdAsync(
            backupId,
            cancellationToken)
            ?? throw new InvalidOperationException(
                "Backup history record is missing.");

        var expectedPackageName =
            $"{backupId:N}{BackupStorageOptions.PackageExtension}";

        if (history.IsDeleted ||
            history.IsSuccessful ||
            history.Status != BackupStatus.InProgress.ToString() ||
            history.FailureCode != "StagingFinalizationPending" ||
            history.BackupFileName != expectedPackageName ||
            !history.IsEncrypted ||
            !history.IsVerified ||
            !history.IncludesDatabase ||
            history.FileSizeBytes is null or <= 0 ||
            string.IsNullOrWhiteSpace(history.Sha256Checksum) ||
            history.Sha256Checksum.Length != 64)
        {
            throw new InvalidOperationException(
                "Backup history is not eligible for reconciliation.");
        }

        var backupPath = _paths.CreateBackupPath(backupId);
        var expectedBackupName = Path.GetFileName(backupPath);

        var records = _journal.Inspect();

        var matches = records.Where(x =>
            string.Equals(
                x.BackupFileName,
                expectedBackupName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].State != SqlBackupJournalState.Finalized)
        {
            throw new InvalidOperationException(
                "A unique finalized journal record is required.");
        }

        var verifiedDatabase = RequireDatabaseIdentity(
            matches[0].DatabaseName, history.DatabaseName);
        var operationId = matches[0].OperationId;

        var execution = _journal.ReadExecutionIdentity(
            operationId)
            ?? throw new InvalidOperationException(
                "Persisted SQL execution identity is missing.");

        var termination = await _terminationGuard
            .ConfirmTerminationAsync(execution.ToSqlIdentity());

        if (termination.Status !=
            SqlBackupTerminationStatus.Confirmed)
        {
            throw new InvalidOperationException(
                "SQL backup termination is not confirmed.");
        }

        var staging = _stagingInspector.Inspect();

        if (staging.Entries.Any(x =>
            string.Equals(
                x.Name,
                expectedBackupName,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Plaintext backup still exists. " +
                "Catalog reconciliation is prohibited.");
        }

        await using (var package =
            await _storage.OpenReadAsync(
                backupId,
                cancellationToken))
        {
            if (!package.CanSeek ||
                package.Length != history.FileSizeBytes.Value ||
                !await _integrity.VerifySha256Async(
                    package,
                    history.Sha256Checksum,
                    cancellationToken))
            {
                throw new InvalidDataException(
                    "Encrypted backup package verification failed.");
            }
        }

        await using (var package =
            await _storage.OpenReadAsync(
                backupId,
                cancellationToken))
        {
            await _encryption.DecryptAsync(
                package,
                Stream.Null,
                recoveryPassphrase: null,
                cancellationToken: cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();

        history.DatabaseName = verifiedDatabase;
        history.IsSuccessful = true;
        history.Status = BackupStatus.Completed.ToString();
        history.FailureCode = null;
        history.BackupCompletedAt = DateTime.UtcNow;
        history.UpdatedAt = DateTime.UtcNow;

        await _catalog.UpsertAsync(
            history,
            CancellationToken.None);
    }
}
    public static class IsolatedFailedBackupCleanup
    {
        public static async Task ExecuteAsync(
            IServiceProvider services)
        {
            ArgumentNullException.ThrowIfNull(services);

            var connectionFactory = services.GetRequiredService<
                SqlBackupConnectionFactory>();

            if (!string.Equals(
                connectionFactory.DatabaseName,
                "AutoGarage_RestoreTests",
                StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Cleanup target database mismatch.");
            }

            var options = services.GetRequiredService<
                BackupStorageOptions>();

            var sqlOptions = services.GetRequiredService<
                SqlServerBackupOptions>();

            var journal = services.GetRequiredService<
                SqlBackupRecoveryJournal>();

            var terminationGuard = new SqlBackupTerminationGuard(
                connectionFactory,
                sqlOptions);

            var finalizer = new SqlBackupPackageFinalizer(
                journal,
                terminationGuard,
                services.GetRequiredService<IBackupCatalogService>(),
                services.GetRequiredService<IBackupStorageService>(),
                services.GetRequiredService<IBackupEncryptionService>(),
                services.GetRequiredService<BackupFileIntegrityService>(),
                services.GetRequiredService<SqlBackupPathValidator>(),
                options,
                connectionFactory);

            await finalizer.ResolveFailedPackageCreationAsync(
                Guid.Parse("e46ee002-4ef9-4fde-a7c6-10160db7eb90"));
        }
    }
