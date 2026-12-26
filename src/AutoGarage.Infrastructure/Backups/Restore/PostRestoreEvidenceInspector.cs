using System.Text.Json;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed record PostRestoreEvidenceResult(
    Guid OperationId,
    Guid SelectedBackupId,
    Guid RecoveryBackupId,
    string SelectedFinding,
    string RecoveryFinding,
    long SelectedPackageBytes,
    long RecoveryPackageBytes,
    bool SelectedPackageAuthenticated,
    bool SelectedCatalogChecksumMatched,
    bool RecoveryPackageAuthenticated,
    bool RecoveryArchiveChecksumMatched,
    bool RequiresReview);

public static class PostRestoreEvidenceInspector
{
    private const string ExpectedDatabase =
        "AutoGarage_RestoreTests";

    private const string ExpectedRoot =
        @"C:\AutoGarage-RestoreTestStorage";

    public static async Task<PostRestoreEvidenceResult>
        InspectTestAsync(
            IServiceProvider services,
            Guid operationId,
            string environment,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Restore evidence inspection requires Windows.");
        }

        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Restore operation ID cannot be empty.",
                nameof(operationId));
        }

        if (environment != "Development" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1")
        {
            throw new InvalidOperationException(
                "Isolated restore inspection is disabled.");
        }

        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") == "1")
        {
            throw new InvalidOperationException(
                "Inspection cannot run during restore execution.");
        }

        var options = services
            .GetRequiredService<BackupStorageOptions>();

        var factory = services
            .GetRequiredService<SqlBackupConnectionFactory>();

        if (!string.Equals(
                Path.TrimEndingDirectorySeparator(
                    Path.GetFullPath(options.RootDirectory)),
                ExpectedRoot,
                StringComparison.OrdinalIgnoreCase) ||
            factory.DatabaseName != ExpectedDatabase)
        {
            throw new InvalidOperationException(
                "Unexpected restore inspection configuration.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var mutex =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var archiveDirectory = Path.Combine(
            options.CatalogDirectory,
            "RestoreArchive");

        var recoveryDirectory = Path.Combine(
            options.CatalogDirectory,
            "Recovery");

        var restoreDirectory = Path.Combine(
            options.CatalogDirectory,
            "Restore");

        ValidateDirectory(options.RootDirectory);
        ValidateDirectory(options.CatalogDirectory);
        ValidateDirectory(archiveDirectory);
        ValidateDirectory(recoveryDirectory);
        ValidateDirectory(restoreDirectory);
        ValidateDirectory(options.PackageDirectory);

        var restoreJournal = services
            .GetRequiredService<OfflineRestoreJournal>();

        if (restoreJournal.Inspect() is not null)
        {
            throw new InvalidOperationException(
                "An active restore journal requires review.");
        }

        var record = await ReadArchiveAsync(
            archiveDirectory,
            operationId,
            cancellationToken);

        if (record.RecoveryBackupId is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            recoveryId == record.BackupHistoryId)
        {
            throw new InvalidDataException(
                "Invalid recovery backup identity.");
        }

        var sqlJournal = new SqlBackupRecoveryJournal(
            recoveryDirectory);

        var entries = sqlJournal.Inspect();

        if (entries.Any(x =>
                x.State is not (
                    SqlBackupJournalState.Finalized or
                    SqlBackupJournalState.Resolved)))
        {
            throw new InvalidOperationException(
                "Unresolved SQL backup journal detected.");
        }

        ValidateFinalizedJournal(
            entries,
            record.BackupHistoryId);

        ValidateFinalizedJournal(
            entries,
            recoveryId);

        var context = services
            .GetRequiredService<AutoGarageDbContext>();

        var catalog = services
            .GetRequiredService<IBackupCatalogService>();

        var storage = services
            .GetRequiredService<IBackupStorageService>();

        var integrity = services
            .GetRequiredService<BackupFileIntegrityService>();

        var encryption = services
            .GetRequiredService<IBackupEncryptionService>();

        var connection = context.Database.GetDbConnection()
            as SqlConnection
            ?? throw new InvalidOperationException(
                "SQL Server connection is required.");

        if (connection.Database != ExpectedDatabase)
        {
            throw new InvalidOperationException(
                "Unexpected catalog database.");
        }

        await context.Database.OpenConnectionAsync(
            cancellationToken);

        try
        {
            if (connection.Database != ExpectedDatabase)
            {
                throw new InvalidOperationException(
                    "Connected to an unexpected database.");
            }

            await factory.VerifyServerIdentityAsync(
                connection,
                cancellationToken);

            var selected = await catalog.GetByIdAsync(
                record.BackupHistoryId,
                cancellationToken);

            var recovery = await catalog.GetByIdAsync(
                recoveryId,
                cancellationToken);

            var assessment =
                PostRestoreCatalogAssessment.Assess(
                    record,
                    selected,
                    recovery,
                    ExpectedDatabase);

            if (assessment.SelectedFinding is not (
                    RestoreCatalogFinding.SelectedSnapshotIncomplete or
                    RestoreCatalogFinding.CompletedMetadataPresent))
            {
                throw new InvalidOperationException(
                    "Selected catalog conflict: " +
                    assessment.SelectedFinding);
            }

            if (assessment.RecoveryFinding is not (
                    RestoreCatalogFinding.RecoveryHistoryMissing or
                    RestoreCatalogFinding.CompletedMetadataPresent))
            {
                throw new InvalidOperationException(
                    "Recovery catalog conflict: " +
                    assessment.RecoveryFinding);
            }

            var selectedChecksum =
                assessment.SelectedFinding ==
                    RestoreCatalogFinding.CompletedMetadataPresent
                    ? selected!.Sha256Checksum
                    : null;

            var selectedSize =
                assessment.SelectedFinding ==
                    RestoreCatalogFinding.CompletedMetadataPresent
                    ? selected!.FileSizeBytes
                    : null;

            var selectedBytes = await InspectPackageAsync(
                storage,
                integrity,
                encryption,
                record.BackupHistoryId,
                selectedSize,
                selectedChecksum,
                cancellationToken);

            var recoveryBytes = await InspectPackageAsync(
                storage,
                integrity,
                encryption,
                recoveryId,
                record.RecoveryPackageSizeBytes,
                record.RecoveryPackageSha256,
                cancellationToken);

            var latestRecord = await ReadArchiveAsync(
                archiveDirectory,
                operationId,
                cancellationToken);

            if (latestRecord != record ||
                restoreJournal.Inspect() is not null)
            {
                throw new InvalidOperationException(
                    "Restore evidence changed during inspection.");
            }

            var latestEntries = sqlJournal.Inspect();

            if (!entries.OrderBy(x => x.OperationId)
                    .SequenceEqual(
                        latestEntries.OrderBy(x => x.OperationId)))
            {
                throw new InvalidOperationException(
                    "SQL backup journal changed during inspection.");
            }

            var latestSelected = await catalog.GetByIdAsync(
                record.BackupHistoryId,
                cancellationToken);

            var latestRecovery = await catalog.GetByIdAsync(
                recoveryId,
                cancellationToken);

            var latestAssessment =
                PostRestoreCatalogAssessment.Assess(
                    record,
                    latestSelected,
                    latestRecovery,
                    ExpectedDatabase);

            if (latestAssessment != assessment ||
                latestSelected?.UpdatedAt != selected?.UpdatedAt ||
                latestRecovery?.UpdatedAt != recovery?.UpdatedAt ||
                latestSelected?.FileSizeBytes !=
                    selected?.FileSizeBytes ||
                latestSelected?.Sha256Checksum !=
                    selected?.Sha256Checksum ||
                latestSelected?.IsProtected !=
                    selected?.IsProtected ||
                latestSelected?.BackupType !=
                    selected?.BackupType ||
                latestSelected?.BackupStartedAt !=
                    selected?.BackupStartedAt ||
                latestRecovery?.BackupStartedAt !=
                    recovery?.BackupStartedAt)
            {
                throw new InvalidOperationException(
                    "Catalog evidence changed during inspection.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            return new PostRestoreEvidenceResult(
                operationId,
                record.BackupHistoryId,
                recoveryId,
                assessment.SelectedFinding.ToString(),
                assessment.RecoveryFinding.ToString(),
                selectedBytes,
                recoveryBytes,
                SelectedPackageAuthenticated: true,
                SelectedCatalogChecksumMatched:
                    selectedChecksum is not null,
                RecoveryPackageAuthenticated: true,
                RecoveryArchiveChecksumMatched: true,
                RequiresReview:
                    assessment.RequiresReview ||
                    selectedChecksum is null);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    public static async Task CompleteReconciledTestAsync(
    IServiceProvider services,
    OfflineRestoreRecord expectedRecord,
    string environment,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(expectedRecord);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Controlled completion requires Windows.");
        }

        if (environment != "Development" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") == "1")
        {
            throw new InvalidOperationException(
                "Controlled completion requires isolated " +
                "Development inspection mode.");
        }

        var options = services
            .GetRequiredService<BackupStorageOptions>();

        var factory = services
            .GetRequiredService<SqlBackupConnectionFactory>();

        if (factory.DatabaseName != ExpectedDatabase ||
            expectedRecord.TargetDatabase != ExpectedDatabase ||
            !string.Equals(
                Path.TrimEndingDirectorySeparator(
                    Path.GetFullPath(options.RootDirectory)),
                ExpectedRoot,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Unexpected controlled completion configuration.");
        }

        if (expectedRecord.OperationId == Guid.Empty ||
            expectedRecord.BackupHistoryId == Guid.Empty ||
            expectedRecord.State != "Executing" ||
            expectedRecord.LastCheckpoint != "CatalogReconciled" ||
            expectedRecord.CheckpointAtUtc is null ||
            expectedRecord.PreviousRestoreHistoryId is null or < 0 ||
            expectedRecord.FailureStage is not null ||
            expectedRecord.FailedAtUtc.HasValue ||
            expectedRecord.SelectedBackupSetGuid
                is not Guid backupSetGuid ||
            backupSetGuid == Guid.Empty ||
            expectedRecord.RecoveryBackupId
                is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            recoveryId == expectedRecord.BackupHistoryId)
        {
            throw new InvalidDataException(
                "Restore journal is not eligible for " +
                "reconciled completion.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var mutex =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var journal = services
            .GetRequiredService<OfflineRestoreJournal>();

        if (journal.Inspect() != expectedRecord)
        {
            throw new InvalidOperationException(
                "Restore journal changed before completion.");
        }

        ValidateDirectory(options.RootDirectory);
        ValidateDirectory(options.CatalogDirectory);
        ValidateDirectory(options.PackageDirectory);
        ValidateDirectory(options.SqlStagingDirectory);

        if (Directory.EnumerateFileSystemEntries(
                options.SqlStagingDirectory).Any())
        {
            throw new InvalidOperationException(
                "SQL staging must be empty before completion.");
        }

        var recoveryDirectory = Path.Combine(
            options.CatalogDirectory,
            "Recovery");

        ValidateDirectory(recoveryDirectory);

        var sqlJournal = new SqlBackupRecoveryJournal(
            recoveryDirectory);

        var entries = sqlJournal.Inspect();

        if (entries.Any(x =>
                x.State is not (
                    SqlBackupJournalState.Finalized or
                    SqlBackupJournalState.Resolved)))
        {
            throw new InvalidOperationException(
                "Unresolved SQL backup journal detected.");
        }

        ValidateFinalizedJournal(
            entries,
            expectedRecord.BackupHistoryId);

        ValidateFinalizedJournal(
            entries,
            recoveryId);

        var context = services
            .GetRequiredService<AutoGarageDbContext>();

        var catalog = services
            .GetRequiredService<IBackupCatalogService>();

        var storage = services
            .GetRequiredService<IBackupStorageService>();

        var integrity = services
            .GetRequiredService<BackupFileIntegrityService>();

        var encryption = services
            .GetRequiredService<IBackupEncryptionService>();

        var connection = context.Database.GetDbConnection()
            as SqlConnection
            ?? throw new InvalidOperationException(
                "SQL Server connection is required.");

        if (connection.Database != ExpectedDatabase)
        {
            throw new InvalidOperationException(
                "Unexpected completion database.");
        }

        await context.Database.OpenConnectionAsync(
            cancellationToken);

        try
        {
            if (connection.Database != ExpectedDatabase)
            {
                throw new InvalidOperationException(
                    "Unexpected connected database.");
            }

            var serverName =
                await factory.VerifyServerIdentityAsync(
                    connection,
                    cancellationToken);

            var snapshot =
                RestoreCatalogSnapshotStore.ReadVerified(
                    expectedRecord.OperationId,
                    serverName,
                    ExpectedDatabase,
                    expectedRecord.BackupHistoryId,
                    recoveryId,
                    backupSetGuid);

            var selectedEntry = snapshot.Selected
                ?? throw new InvalidDataException(
                    "Selected snapshot entry is missing.");

            var recoveryEntry = snapshot.Recovery
                ?? throw new InvalidDataException(
                    "Recovery snapshot entry is missing.");

            if (snapshot.CapturedAtUtc <
                    expectedRecord.CreatedAtUtc ||
                snapshot.CapturedAtUtc >
                    expectedRecord.CheckpointAtUtc.Value ||
                recoveryEntry.FileSizeBytes !=
                    expectedRecord.RecoveryPackageSizeBytes ||
                !string.Equals(
                    recoveryEntry.Sha256Checksum,
                    expectedRecord.RecoveryPackageSha256,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "Snapshot and restore journal evidence conflict.");
            }

            var selected = await catalog.GetByIdAsync(
                expectedRecord.BackupHistoryId,
                cancellationToken)
                ?? throw new InvalidDataException(
                    "Reconciled selected history is missing.");

            var recovery = await catalog.GetByIdAsync(
                recoveryId,
                cancellationToken)
                ?? throw new InvalidDataException(
                    "Reconciled recovery history is missing.");

            var actualSelected =
                RestoreCatalogSnapshot.CaptureEntry(
                    selected,
                    ExpectedDatabase,
                    isRecovery: false);

            var actualRecovery =
                RestoreCatalogSnapshot.CaptureEntry(
                    recovery,
                    ExpectedDatabase,
                    isRecovery: true);

            if (actualSelected != selectedEntry ||
                actualRecovery != recoveryEntry)
            {
                throw new InvalidDataException(
                    "Catalog metadata conflicts with the " +
                    "protected restore snapshot.");
            }

            await InspectPackageAsync(
                storage,
                integrity,
                encryption,
                selectedEntry.BackupHistoryId,
                selectedEntry.FileSizeBytes,
                selectedEntry.Sha256Checksum,
                cancellationToken);

            await InspectPackageAsync(
                storage,
                integrity,
                encryption,
                recoveryEntry.BackupHistoryId,
                recoveryEntry.FileSizeBytes,
                recoveryEntry.Sha256Checksum,
                cancellationToken);

            var verification =
                new PostRestoreVerificationService(factory);

            await verification.VerifyAsync(
                expectedRecord.PreviousRestoreHistoryId.Value,
                backupSetGuid,
                cancellationToken);

            var latestSelected = await catalog.GetByIdAsync(
                selectedEntry.BackupHistoryId,
                cancellationToken)
                ?? throw new InvalidDataException(
                    "Selected history disappeared.");

            var latestRecovery = await catalog.GetByIdAsync(
                recoveryEntry.BackupHistoryId,
                cancellationToken)
                ?? throw new InvalidDataException(
                    "Recovery history disappeared.");

            if (RestoreCatalogSnapshot.CaptureEntry(
                    latestSelected,
                    ExpectedDatabase,
                    isRecovery: false) != selectedEntry ||
                RestoreCatalogSnapshot.CaptureEntry(
                    latestRecovery,
                    ExpectedDatabase,
                    isRecovery: true) != recoveryEntry)
            {
                throw new InvalidDataException(
                    "Catalog metadata changed during completion.");
            }

            var latestSnapshot =
                RestoreCatalogSnapshotStore.ReadVerified(
                    expectedRecord.OperationId,
                    serverName,
                    ExpectedDatabase,
                    expectedRecord.BackupHistoryId,
                    recoveryId,
                    backupSetGuid);

            if (latestSnapshot != snapshot)
            {
                throw new InvalidDataException(
                    "Protected restore snapshot changed.");
            }

            var latestEntries = sqlJournal.Inspect();

            if (!entries.OrderBy(x => x.OperationId)
                    .SequenceEqual(
                        latestEntries.OrderBy(x => x.OperationId)))
            {
                throw new InvalidDataException(
                    "SQL backup journal changed during completion.");
            }

            ValidateDirectory(options.SqlStagingDirectory);

            if (Directory.EnumerateFileSystemEntries(
                    options.SqlStagingDirectory).Any())
            {
                throw new InvalidOperationException(
                    "SQL staging changed during completion.");
            }

            if (journal.Inspect() != expectedRecord)
            {
                throw new InvalidOperationException(
                    "Restore journal changed during completion.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            journal.MarkCompleted(expectedRecord.OperationId);

            var completed = journal.Inspect()
                ?? throw new InvalidOperationException(
                    "Completed restore journal is missing.");

            if (completed.State != "Completed" ||
                completed.LastCheckpoint != "CatalogReconciled" ||
                completed.OperationId != expectedRecord.OperationId ||
                completed.BackupHistoryId !=
                    expectedRecord.BackupHistoryId ||
                completed.RecoveryBackupId != recoveryId ||
                completed.SelectedBackupSetGuid != backupSetGuid ||
                completed.PreviousRestoreHistoryId !=
                    expectedRecord.PreviousRestoreHistoryId)
            {
                throw new InvalidDataException(
                    "Completed restore evidence mismatch.");
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private static async Task<OfflineRestoreRecord>
        ReadArchiveAsync(
            string directory,
            Guid operationId,
            CancellationToken cancellationToken)
    {
        ValidateDirectory(directory);

        var path = Path.Combine(
            directory,
            $"{operationId:N}.json");

        var attributes = File.GetAttributes(path);

        if ((attributes & FileAttributes.ReparsePoint) != 0 ||
            (attributes & FileAttributes.Directory) != 0)
        {
            throw new InvalidDataException(
                "Invalid restore archive file.");
        }

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            4096,
            FileOptions.Asynchronous);

        if (stream.Length is <= 0 or > 65536 ||
            (File.GetAttributes(stream.SafeFileHandle) &
                FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException(
                "Invalid restore archive size or attributes.");
        }

        var record = await JsonSerializer
            .DeserializeAsync<OfflineRestoreRecord>(
                stream,
                cancellationToken: cancellationToken);

        if (record is null ||
            record.OperationId != operationId ||
            record.BackupHistoryId == Guid.Empty ||
            record.State != "Completed" ||
            record.TargetDatabase != ExpectedDatabase ||
            record.FailureStage is not null ||
            record.FailedAtUtc.HasValue)
        {
            throw new InvalidDataException(
                "Invalid completed restore archive.");
        }

        return record;
    }

    private static void ValidateFinalizedJournal(
        IReadOnlyList<SqlBackupJournalRecord> entries,
        Guid backupId)
    {
        var expectedName = $"{backupId:N}.bak";

        var matches = entries
            .Where(x => string.Equals(
                x.BackupFileName,
                expectedName,
                StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (matches.Length != 1 ||
            matches[0].OperationId == Guid.Empty ||
            matches[0].DatabaseName != ExpectedDatabase ||
            matches[0].State !=
                SqlBackupJournalState.Finalized)
        {
            throw new InvalidOperationException(
                "Unique finalized SQL backup evidence is required.");
        }
    }

    private static async Task<long> InspectPackageAsync(
        IBackupStorageService storage,
        BackupFileIntegrityService integrity,
        IBackupEncryptionService encryption,
        Guid backupId,
        long? expectedSize,
        string? expectedChecksum,
        CancellationToken cancellationToken)
    {
        if (expectedSize.HasValue !=
            (expectedChecksum is not null))
        {
            throw new InvalidDataException(
                "Incomplete integrity evidence.");
        }

        await using var package = await storage.OpenReadAsync(
            backupId,
            cancellationToken);

        if (!package.CanRead ||
            !package.CanSeek ||
            package.Length <= 0)
        {
            throw new InvalidDataException(
                "Invalid encrypted backup stream.");
        }

        var length = package.Length;

        if (expectedSize.HasValue &&
            length != expectedSize.Value)
        {
            throw new InvalidDataException(
                "Backup package size mismatch.");
        }

        if (expectedChecksum is not null)
        {
            package.Position = 0;

            if (!await integrity.VerifySha256Async(
                    package,
                    expectedChecksum,
                    cancellationToken))
            {
                throw new InvalidDataException(
                    "Backup package checksum mismatch.");
            }
        }

        package.Position = 0;

        await encryption.DecryptAsync(
            package,
            Stream.Null,
            recoveryPassphrase: null,
            cancellationToken: cancellationToken);

        if (package.Position != length ||
            package.Length != length)
        {
            throw new InvalidDataException(
                "Unexpected encrypted package content.");
        }

        return length;
    }

    private static void ValidateDirectory(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            throw new InvalidDataException(
                "An absolute directory path is required.");
        }

        var current = new DirectoryInfo(
            Path.GetFullPath(path));

        while (current is not null)
        {
            if (!current.Exists ||
                (current.Attributes &
                    FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException(
                    "Unsafe evidence directory.");
            }

            current = current.Parent;
        }
    }
}