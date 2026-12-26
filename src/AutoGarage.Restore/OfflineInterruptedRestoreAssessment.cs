using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AutoGarage.Restore;

internal static class OfflineInterruptedRestoreAssessment
{
    public static async Task<int> ExecuteAsync(
        BackupStorageOptions options,
        SqlBackupConnectionFactory connectionFactory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(connectionFactory);

        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Interrupted restore assessment requires Windows.");
        }

        var journal = new OfflineRestoreJournal(options);

        var record = journal.Inspect();

        if (record is null)
        {
            Console.WriteLine(
                "No active offline restore journal exists.");

            return 0;
        }

        if (!string.Equals(
                record.TargetDatabase,
                connectionFactory.DatabaseName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Restore journal target does not match " +
                "the configured database.");
        }

        Console.WriteLine(
            $"Operation: {record.OperationId}");

        Console.WriteLine(
            $"Selected backup: {record.BackupHistoryId}");

        Console.WriteLine(
            "SQL backup set identity: " +
            (record.SelectedBackupSetGuid?.ToString("D")
                ?? "Not recorded"));

        Console.WriteLine(
            $"Target database: {record.TargetDatabase}");

        Console.WriteLine(
            $"State: {record.State}");

        Console.WriteLine(
            $"Last checkpoint: {record.LastCheckpoint ?? "None"}");

        Console.WriteLine(
            $"Failure stage: {record.FailureStage ?? "None"}");

        if (record.State == "Completed")
        {
            Console.WriteLine(
                "The journal is already marked completed. " +
                "Interrupted restore assessment is unnecessary.");

            return 0;
        }

        ValidateCheckpoint(record);

        Console.Error.WriteLine(
            "An unfinished restoration exists. " +
            "Automatic recovery is prohibited.");

        InspectStaging(options, record);

        if (record.RecoveryBackupId.HasValue ||
            record.RecoveryPackageSha256 is not null ||
            record.RecoveryPackageSizeBytes.HasValue)
        {
            Console.WriteLine(
                "Verifying recorded recovery evidence.");

            await OfflineRecoveryEvidence.VerifyAsync(
                options,
                cancellationToken);
        }
        else
        {
            Console.Error.WriteLine(
                "No recovery package evidence was recorded.");

            if (record.State == "Executing" ||
                record.LastCheckpoint is not null)
            {
                throw new InvalidDataException(
                    "Execution evidence exists without " +
                    "a recorded recovery backup.");
            }
        }

        var verification =
            new PostRestoreVerificationService(
                connectionFactory);

        var currentHistoryId =
            await verification.CaptureRestoreHistoryIdAsync(
                cancellationToken);

        Console.WriteLine(
            $"Current restore history ID: {currentHistoryId}");

        if (record.PreviousRestoreHistoryId is int baseline)
        {
            Console.WriteLine(
                $"Recorded restore history baseline: {baseline}");

            if (currentHistoryId < baseline)
            {
                throw new InvalidDataException(
                    "SQL restore history is older than " +
                    "the recorded baseline.");
            }

            if (currentHistoryId == baseline)
            {
                Console.Error.WriteLine(
                    "No newer restore history was found. " +
                    "The SQL restoration outcome remains unconfirmed.");
            }
            else if (record.SelectedBackupSetGuid is not Guid
                     selectedBackupSetGuid ||
                     selectedBackupSetGuid == Guid.Empty)
            {
                Console.Error.WriteLine(
                    "The restore journal does not contain " +
                    "a verified SQL backup set identity.");

                Console.Error.WriteLine(
                    "Exact backup identity verification is unavailable. " +
                    "Manual recovery review is required.");
            }
            else
            {
                Console.WriteLine(
                    "Newer SQL restore history was found.");

                await verification.VerifyAsync(
                    baseline,
                    selectedBackupSetGuid,
                    cancellationToken);

                Console.WriteLine(
                    "Database availability verification passed.");

                Console.WriteLine(
                    "SQL restore history verification passed.");

                Console.WriteLine(
                    "The restored SQL backup set identity matches " +
                    "the identity recorded before restoration.");

                Console.WriteLine(
                    "The restore journal remains unchanged.");
            }
        }
        else
        {
            Console.Error.WriteLine(
                "No restore history baseline was recorded.");

            Console.Error.WriteLine(
                "The SQL restoration outcome cannot be established.");
        }

        var latest = journal.Inspect();

        if (latest is null || latest != record)
        {
            throw new InvalidOperationException(
                "The restore journal changed during assessment.");
        }

        Console.WriteLine(
            "Interrupted restore assessment finished.");

        Console.WriteLine(
            "No database restoration was executed.");

        Console.WriteLine(
            "No restore journal state was changed.");

        Console.WriteLine(
            "No staging files were deleted.");

        Console.Error.WriteLine(
            "Manual recovery review is still required.");

        return 4;
    }

    public static async Task CompleteVerifiedTestAsync(
        IConfiguration configuration,
        BackupStorageOptions options,
        SqlBackupConnectionFactory connectionFactory,
        Guid operationId,
        string environment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(connectionFactory);

        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "Interrupted restore resolution requires Windows.");
        }

        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Restore operation ID is required.",
                nameof(operationId));
        }

        const string expectedDatabase =
            "AutoGarage_RestoreTests";

        var expectedRoot = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(
                @"C:\AutoGarage-RestoreTestStorage"));

        if (environment != "Development" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1" ||
            !string.Equals(
                options.RootDirectory,
                expectedRoot,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                connectionFactory.DatabaseName,
                expectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Interrupted restore resolution requires " +
                "the approved isolated test environment.");
        }

        var journal = new OfflineRestoreJournal(options);

        var record = journal.Inspect()
            ?? throw new InvalidOperationException(
                "No interrupted restore journal exists.");

        if (record.OperationId != operationId ||
            record.State != "Executing" ||
            record.LastCheckpoint != "CatalogReconciled" ||
            record.FailureStage is not null ||
            record.FailedAtUtc.HasValue ||
            !string.Equals(
                record.TargetDatabase,
                expectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The restore operation is not eligible " +
                "for controlled completion.");
        }

        ValidateCheckpoint(record);

        if (record.SelectedBackupSetGuid is not Guid
                selectedBackupSetGuid ||
            selectedBackupSetGuid == Guid.Empty ||
            record.PreviousRestoreHistoryId is not int baseline ||
            baseline < 0)
        {
            throw new InvalidDataException(
                "Verified SQL backup identity or restore " +
                "history baseline is missing.");
        }

        if (record.RecoveryBackupId is not Guid recoveryId ||
            recoveryId == Guid.Empty ||
            recoveryId == record.BackupHistoryId ||
            record.RecoveryPackageSizeBytes is null or <= 0 ||
            string.IsNullOrWhiteSpace(
                record.RecoveryPackageSha256) ||
            record.RecoveryPackageSha256.Length != 64 ||
            !record.RecoveryPackageSha256.All(Uri.IsHexDigit))
        {
            throw new InvalidDataException(
                "Recovery backup evidence is incomplete.");
        }

        Console.WriteLine(
            $"Reviewing operation: {record.OperationId}");

        Console.WriteLine(
            $"Selected backup: {record.BackupHistoryId}");

        Console.WriteLine(
            $"SQL backup set: {selectedBackupSetGuid}");

        InspectStaging(options, record);

        await OfflineRecoveryEvidence.VerifyAsync(
            options,
            cancellationToken);

        Console.WriteLine(
            "Recovery package evidence verified.");

        var verification =
            new PostRestoreVerificationService(
                connectionFactory);

        await verification.VerifyAsync(
            baseline,
            selectedBackupSetGuid,
            cancellationToken);

        Console.WriteLine(
            "Restored database and exact backup identity verified.");

        cancellationToken.ThrowIfCancellationRequested();

        InspectStaging(options, record);

        var latest = journal.Inspect();

        if (latest is null || latest != record)
        {
            throw new InvalidOperationException(
                "Restore journal changed during verification.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var completionProvider =
            OfflineRestoreServices.Create(
                configuration,
                options);

        using var completionScope =
            completionProvider.CreateScope();

        await PostRestoreEvidenceInspector
            .CompleteReconciledTestAsync(
                completionScope.ServiceProvider,
                record,
                environment,
                cancellationToken);

        var completed = journal.Inspect()
            ?? throw new InvalidOperationException(
                "Completed restore journal is missing.");

        if (completed.OperationId != operationId ||
            completed.State != "Completed" ||
            completed.LastCheckpoint != "CatalogReconciled" ||
            completed.SelectedBackupSetGuid != selectedBackupSetGuid ||
            completed.BackupHistoryId != record.BackupHistoryId ||
            completed.RecoveryBackupId != record.RecoveryBackupId ||
            completed.PreviousRestoreHistoryId != baseline ||
            completed.TargetDatabase != expectedDatabase)
        {
            throw new InvalidOperationException(
                "Restore completion journal verification failed.");
        }

        Console.WriteLine(
            "Interrupted test restore completed after verification.");

        Console.WriteLine(
            "No database restoration was executed.");

        Console.WriteLine(
            "No backup or staging files were deleted.");
    }

    private static void ValidateCheckpoint(
        OfflineRestoreRecord record)
    {
        if (record.CreatedAtUtc == default ||
            record.UpdatedAtUtc == default ||
            record.UpdatedAtUtc < record.CreatedAtUtc)
        {
            throw new InvalidDataException(
                "Invalid restore journal timestamps.");
        }

        if (record.LastCheckpoint is null)
        {
            if (record.CheckpointAtUtc.HasValue ||
                record.PreviousRestoreHistoryId.HasValue)
            {
                throw new InvalidDataException(
                    "Restore checkpoint metadata is inconsistent.");
            }

            return;
        }

        if (record.State == "Preparing")
        {
            throw new InvalidDataException(
                "A preparing restoration cannot contain " +
                "an execution checkpoint.");
        }

        if (record.LastCheckpoint is not (
            "RestoreCommandPending" or
            "RestoreCommandReturned" or
            "DatabaseVerified" or
            "StagingCleaned" or
            "CatalogReconciled"))
        {
            throw new InvalidDataException(
                "Unknown restore execution checkpoint.");
        }

        if (record.PreviousRestoreHistoryId is null or < 0 ||
            record.CheckpointAtUtc is not DateTime checkpoint ||
            checkpoint < record.CreatedAtUtc ||
            checkpoint > record.UpdatedAtUtc)
        {
            throw new InvalidDataException(
                "Invalid restore checkpoint evidence.");
        }
    }

    private static void InspectStaging(
        BackupStorageOptions options,
        OfflineRestoreRecord record)
    {
        var stagingPath = Path.GetFullPath(
            Path.Combine(
                options.RootDirectory,
                "Temp",
                "SqlStaging"));

        DirectoryInfo? directory =
            new DirectoryInfo(stagingPath);

        while (directory is not null)
        {
            if (!directory.Exists ||
                (directory.Attributes &
                 FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "Unsafe or missing SQL staging directory.");
            }

            directory = directory.Parent;
        }

        var entries = Directory
            .EnumerateFileSystemEntries(stagingPath)
            .Take(2)
            .ToArray();

        if (entries.Length == 0)
        {
            Console.WriteLine(
                "SQL staging directory is empty.");

            return;
        }

        if (entries.Length != 1)
        {
            throw new InvalidDataException(
                "Multiple SQL staging entries require review.");
        }

        var attributes = File.GetAttributes(entries[0]);

        if ((attributes &
            (FileAttributes.Directory |
             FileAttributes.ReparsePoint)) != 0)
        {
            throw new InvalidDataException(
                "Unexpected SQL staging entry.");
        }

        var expectedName =
            $"{record.BackupHistoryId:N}.bak";

        if (!string.Equals(
                Path.GetFileName(entries[0]),
                expectedName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "An unrelated SQL staging file exists.");
        }

        if (record.LastCheckpoint is
            "StagingCleaned" or
            "CatalogReconciled")
        {
            throw new InvalidDataException(
                "Unexpected plaintext staging content exists " +
                "after verified staging cleanup.");
        }

        Console.Error.WriteLine(
            "A plaintext staging file matches the expected " +
            "filename. Ownership and integrity remain unverified.");

        Console.Error.WriteLine(
            "The staging file has been preserved.");
    }
}