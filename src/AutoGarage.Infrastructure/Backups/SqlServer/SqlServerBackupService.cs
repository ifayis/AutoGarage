using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Restore;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Runtime.ExceptionServices;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

public sealed class SqlServerBackupService
    : ISqlServerBackupService
{
    private readonly SqlBackupConnectionFactory _connectionFactory;
    private readonly SqlBackupPathValidator _pathValidator;
    private readonly int _backupTimeout;
    private readonly int _verificationTimeout;
    private readonly SqlBackupFileCleanup _fileCleanup;
    private readonly SqlBackupOperationLock _operationLock;
    private readonly ISqlBackupCommandExecutor _commandExecutor;
    private readonly ISqlBackupTerminationGuard _terminationGuard;
    private readonly SqlBackupRecoveryJournal? _recoveryJournal;
    private readonly SqlBackupRecoveryGate? _recoveryGate;
    private OfflineRestoreJournal? _offlineRestoreJournal;


    public SqlServerBackupService(
        SqlBackupConnectionFactory connectionFactory,
        SqlBackupPathValidator pathValidator,
        SqlServerBackupOptions options,
        OfflineRestoreJournal offlineRestoreJournal)
        : this(
            connectionFactory,
            pathValidator,
            options,
            new SqlBackupCommandExecutor())
    {
        ArgumentNullException.ThrowIfNull(
            offlineRestoreJournal);

        _offlineRestoreJournal = offlineRestoreJournal;

        var isolatedRestore =
            string.Equals(
                Environment.GetEnvironmentVariable(
                    "AUTOGARAGE_ISOLATED_RESTORE_TEST"),
                "1",
                StringComparison.Ordinal)
            &&
            string.Equals(
                connectionFactory.DatabaseName,
                "AutoGarage_RestoreTests",
                StringComparison.Ordinal);

        var recovery = isolatedRestore
            ? SqlBackupProductionRecovery
                .CreateForIsolatedRestore(
                    pathValidator,
                    connectionFactory)
            : SqlBackupProductionRecovery.Create(
                pathValidator,
                connectionFactory);

        _recoveryJournal = recovery.Journal;
        _recoveryGate = recovery.Gate;
    }

    public SqlServerBackupService(
        SqlBackupConnectionFactory connectionFactory,
        SqlBackupPathValidator pathValidator,
        SqlServerBackupOptions options)
        : this(
            connectionFactory,
            pathValidator,
            options,
            new SqlBackupCommandExecutor())
    {
        var recovery =
            SqlBackupProductionRecovery.Create(
                pathValidator,
                connectionFactory);

        _recoveryJournal = recovery.Journal;
        _recoveryGate = recovery.Gate;
    }

    internal SqlServerBackupService(
        SqlBackupConnectionFactory connectionFactory,
        SqlBackupPathValidator pathValidator,
        SqlServerBackupOptions options,
        ISqlBackupCommandExecutor commandExecutor)
        : this(
            connectionFactory,
            pathValidator,
            options,
            commandExecutor,
            new SqlBackupTerminationGuard(
                connectionFactory,
                options))
    {
    }

    internal SqlServerBackupService(
        SqlBackupConnectionFactory connectionFactory,
        SqlBackupPathValidator pathValidator,
        SqlServerBackupOptions options,
        ISqlBackupCommandExecutor commandExecutor,
        ISqlBackupTerminationGuard terminationGuard)
        : this(
            connectionFactory,
            pathValidator,
            options,
            commandExecutor,
            terminationGuard,
            null,
            null)
    {
    }

    internal SqlServerBackupService(
        SqlBackupConnectionFactory connectionFactory,
        SqlBackupPathValidator pathValidator,
        SqlServerBackupOptions options,
        ISqlBackupCommandExecutor commandExecutor,
        ISqlBackupTerminationGuard terminationGuard,
        SqlBackupRecoveryJournal? recoveryJournal,
        SqlBackupRecoveryGate? recoveryGate)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(pathValidator);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(commandExecutor);
        ArgumentNullException.ThrowIfNull(terminationGuard);

        if ((recoveryJournal is null) != (recoveryGate is null))
        {
            throw new ArgumentException(
                "Recovery journal and recovery gate " +
                "must be provided together.");
        }

        options.Validate();

        _connectionFactory = connectionFactory;
        _pathValidator = pathValidator;

        _backupTimeout =
            options.BackupCommandTimeoutSeconds;

        _verificationTimeout =
            options.VerificationCommandTimeoutSeconds;

        _fileCleanup =
            new SqlBackupFileCleanup(pathValidator);

        _operationLock =
            new SqlBackupOperationLock();

        _commandExecutor = commandExecutor;
        _terminationGuard = terminationGuard;

        _recoveryJournal = recoveryJournal;
        _recoveryGate = recoveryGate;
    }


    public async Task CreateFullBackupAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await _operationLock.AcquireAsync(
                cancellationToken);

        using var crossProcessLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var path =
            _pathValidator.ValidateForCreation(
                serverBackupPath);

        Guid? recoveryOperationId = null;

        if (_recoveryGate is not null)
        {
            _recoveryGate.RequireSafeToStart();

            recoveryOperationId = _recoveryJournal!.Begin(
                _connectionFactory.DatabaseName,
                Path.GetFileName(path));
        }

        var ownsBackupFile = false;

        var executionMayHaveStarted = false;

        SqlBackupExecutionIdentity? executionIdentity =
            null;

        try
        {
            SqlConnection? connection = null;

            SqlCommand? command = null;

            Exception? executionFailure = null;

            try
            {
                connection =
                    await _connectionFactory.OpenAsync(
                        cancellationToken);

                await ValidateTargetDatabaseAsync(
                    connection,
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                executionIdentity =
                    await _terminationGuard.CaptureAsync(
                        connection,
                        cancellationToken);

                if (executionIdentity is null)
                {
                    throw new InvalidOperationException(
                        "SQL backup execution identity " +
                        "could not be captured.");
                }

                if (recoveryOperationId.HasValue)
                {
                    _recoveryJournal!.AttachExecutionIdentity(
                        recoveryOperationId.Value,
                        executionIdentity);
                }

                cancellationToken.ThrowIfCancellationRequested();

                using (var reservation = new FileStream(
                    path,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None))
                {
                    ownsBackupFile = true;
                }

                cancellationToken.ThrowIfCancellationRequested();

                var databaseIdentifier =
                    QuoteIdentifier(
                        _connectionFactory.DatabaseName);

                command = connection.CreateCommand();

                command.CommandTimeout =
                    _backupTimeout;

                command.CommandText = $"""
                BACKUP DATABASE {databaseIdentifier}
                TO DISK = @BackupPath
                WITH
                    COPY_ONLY,
                    INIT,
                    CHECKSUM,
                    STOP_ON_ERROR,
                    STATS = 10;
                """;

                AddPathParameter(command, path);

                cancellationToken.ThrowIfCancellationRequested();

                executionMayHaveStarted = true;

                await _commandExecutor.ExecuteAsync(
                    command,
                    cancellationToken);
            }
            catch (Exception exception)
            {
                executionFailure = exception;
            }
            finally
            {
                executionFailure =
                    await DisposeBackupResourceAsync(
                        command,
                        executionFailure,
                        "BackupCommandDisposalException");

                executionFailure =
                    await DisposeBackupResourceAsync(
                        connection,
                        executionFailure,
                        "BackupConnectionDisposalException");
            }

            if (executionFailure is not null)
            {
                ExceptionDispatchInfo
                    .Capture(executionFailure)
                    .Throw();
            }

            cancellationToken.ThrowIfCancellationRequested();

            _pathValidator.ValidateExisting(path);
        }

        catch (Exception exception)
        {
            if (ownsBackupFile)
            {
                await CleanupFailedBackupAsync(
                    path,
                    executionMayHaveStarted,
                    executionIdentity,
                    exception);
            }

            if (recoveryOperationId.HasValue)
            {
                exception.Data["BackupRecoveryPending"] = true;
                exception.Data["BackupRecoveryOperationId"] =
                    recoveryOperationId.Value;
            }

            throw;
        }

        if (recoveryOperationId.HasValue)
        {
            _recoveryJournal!.MarkCompleted(
                recoveryOperationId.Value);
        }
    }

    private static async Task<Exception?>
    DisposeBackupResourceAsync(
        IAsyncDisposable? resource,
        Exception? originalException,
        string diagnosticKey)
    {
        if (resource is null)
        {
            return originalException;
        }

        try
        {
            await resource.DisposeAsync();

            return originalException;
        }
        catch (Exception disposalException)
        {
            if (originalException is null)
            {
                return disposalException;
            }

            originalException.Data[diagnosticKey] =
                disposalException;

            return originalException;
        }
    }

    private async Task CleanupFailedBackupAsync(
    string path,
    bool executionMayHaveStarted,
    SqlBackupExecutionIdentity? executionIdentity,
    Exception originalException)
    {
        if (executionMayHaveStarted)
        {
            if (executionIdentity is null)
            {
                MarkCleanupDeferred(
                    originalException,
                    path,
                    "MissingExecutionIdentity");

                return;
            }

            try
            {
                var result =
                    await _terminationGuard
                        .ConfirmTerminationAsync(
                            executionIdentity);

                if (result.Status !=
                    SqlBackupTerminationStatus.Confirmed)
                {
                    MarkCleanupDeferred(
                        originalException,
                        path,
                        result.Status.ToString());

                    originalException.Data[
                        "BackupTerminationResult"] =
                            result;

                    return;
                }
            }
            catch (Exception verificationException)
            {
                MarkCleanupDeferred(
                    originalException,
                    path,
                    "GuardException");

                originalException.Data[
                    "BackupTerminationException"] =
                        verificationException;

                return;
            }
        }

        try
        {
            await _fileCleanup.DeleteAsync(path);
        }
        catch (Exception cleanupException)
        {
            originalException.Data[
                "BackupCleanupFailed"] = true;

            originalException.Data[
                "BackupCleanupException"] =
                    cleanupException;

            originalException.Data[
                "BackupCleanupPath"] = path;
        }
    }

    private static void MarkCleanupDeferred(
    Exception originalException,
    string path,
    string terminationStatus)
    {
        originalException.Data[
            "BackupCleanupFailed"] = true;

        originalException.Data[
            "BackupCleanupDeferred"] = true;

        originalException.Data[
            "BackupCleanupPath"] = path;

        originalException.Data[
            "BackupTerminationStatus"] =
                terminationStatus;
    }


    public async Task VerifyAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        _ = await VerifyAndGetBackupSetGuidAsync(
            serverBackupPath,
            cancellationToken);
    }

    public async Task<Guid> VerifyAndGetBackupSetGuidAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await _operationLock.AcquireAsync(
                cancellationToken);

        using var crossProcessLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var path =
            _pathValidator.ValidateExisting(
                serverBackupPath);

        await using var connection =
            await _connectionFactory.OpenAsync(
                cancellationToken);

        await _connectionFactory.VerifyServerIdentityAsync(
            connection,
            cancellationToken);

        var metadata = await ReadMetadataCoreAsync(
            connection,
            path,
            cancellationToken);

        ValidateMetadata(metadata);

        await using var command =
            connection.CreateCommand();

        command.CommandTimeout =
            _verificationTimeout;

        command.CommandText = """
        RESTORE VERIFYONLY
        FROM DISK = @BackupPath
        WITH
            FILE = 1,
            CHECKSUM,
            STOP_ON_ERROR;
        """;

        AddPathParameter(command, path);

        await command.ExecuteNonQueryAsync(
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        return metadata.BackupSetGuid;
    }

    public async Task<SqlBackupMetadata> ReadMetadataAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var operationLock =
            await _operationLock.AcquireAsync(
                cancellationToken);

        using var crossProcessLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var path =
            _pathValidator.ValidateExisting(
                serverBackupPath);

        await using var connection =
            await _connectionFactory.OpenAsync(
                cancellationToken);

        var metadata = await ReadMetadataCoreAsync(
            connection,
            path,
            cancellationToken);

        ValidateMetadata(metadata);

        return metadata;
    }

    public async Task RestoreAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "SQL restoration requires Windows.");
        }

        var isAllowedTestDatabase =
            string.Equals(
                _connectionFactory.DatabaseName,
                "AutoGarage_BackupTests",
                StringComparison.Ordinal) ||
            string.Equals(
                _connectionFactory.DatabaseName,
                "AutoGarage_RestoreTests",
                StringComparison.Ordinal);

        if (!isAllowedTestDatabase)
        {
            throw new InvalidOperationException(
                "SQL restoration is restricted to isolated test databases. " +
                "Production database restoration remains disabled.");
        }

        if (!string.Equals(
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE"),
            "1",
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "SQL restoration requires offline restore mode.");
        }

        if (!string.Equals(
        Environment.GetEnvironmentVariable(
            "AUTOGARAGE_ISOLATED_RESTORE_TEST"),
        "1",
        StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "SQL restoration requires explicit " +
                "isolated test execution.");
        }

        using var operationLock =
            await _operationLock.AcquireAsync(
                cancellationToken);

        using var crossProcessLock =
            await SqlBackupCrossProcessLock.AcquireAsync(
                cancellationToken);

        var path = _pathValidator.ValidateExisting(
            serverBackupPath);

        if (_recoveryGate is null ||
            _offlineRestoreJournal is null)
        {
            throw new InvalidOperationException(
                "Offline restore recovery protection is not configured.");
        }

        var restoreRecord = _offlineRestoreJournal.Inspect()
            ?? throw new InvalidOperationException(
                "Offline restore journal is missing.");

        if (restoreRecord.OperationId == Guid.Empty ||
    restoreRecord.BackupHistoryId == Guid.Empty ||
    restoreRecord.State != "Executing" ||
    restoreRecord.LastCheckpoint != "RestoreCommandPending" ||
    restoreRecord.CheckpointAtUtc is null ||
    restoreRecord.PreviousRestoreHistoryId is null or < 0 ||
    restoreRecord.FailureStage is not null ||
    restoreRecord.FailedAtUtc.HasValue ||
    restoreRecord.SelectedBackupSetGuid is null ||
    restoreRecord.SelectedBackupSetGuid == Guid.Empty)
        {
            throw new InvalidOperationException(
                "The restore journal does not authorize " +
                "SQL database execution.");
        }

        if (restoreRecord.RecoveryBackupId is null ||
            restoreRecord.RecoveryBackupId == Guid.Empty ||
            restoreRecord.RecoveryBackupId ==
                restoreRecord.BackupHistoryId ||
            restoreRecord.RecoveryPackageSizeBytes is null or <= 0 ||
            string.IsNullOrWhiteSpace(
                restoreRecord.RecoveryPackageSha256) ||
            restoreRecord.RecoveryPackageSha256.Length != 64 ||
            !restoreRecord.RecoveryPackageSha256.All(Uri.IsHexDigit))
        {
            throw new InvalidDataException(
                "Verified recovery backup evidence is required " +
                "before SQL database execution.");
        }

        var expectedRestorePath =
            _pathValidator.CreateBackupPath(
                restoreRecord.BackupHistoryId);

        if (!string.Equals(
                path,
                expectedRestorePath,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The SQL staging path does not match " +
                "the authorized restore backup.");
        }


        if (!string.Equals(
            restoreRecord.TargetDatabase,
            _connectionFactory.DatabaseName,
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Restore journal target database mismatch.");
        }

        _recoveryGate.RequireSafeForRestore(
            path,
            _offlineRestoreJournal);

        await using var connection =
            await _connectionFactory.OpenAsync(
                cancellationToken);

        if (!string.Equals(
            connection.Database,
            "master",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Offline restore requires a master database connection.");
        }

        await _connectionFactory.VerifyServerIdentityAsync(
            connection,
            cancellationToken);

        var metadata = await ReadMetadataCoreAsync(
            connection,
            path,
            cancellationToken);
        await ValidateTargetDatabaseAsync(
            connection,
            cancellationToken);

        ValidateMetadata(metadata);

        if (metadata.BackupSetGuid == Guid.Empty ||
            metadata.BackupSetGuid !=
                restoreRecord.SelectedBackupSetGuid)
        {
            throw new InvalidDataException(
                "The SQL backup set identity does not match " +
                "the authorized restore journal. " +
                "Database restoration is blocked.");
        }

        await SqlRestoreFileLayoutGuard.ValidateAsync(connection,
            path,
            _connectionFactory.DatabaseName,
            cancellationToken);

        await using (var verify = connection.CreateCommand())
        {
            verify.CommandTimeout = _verificationTimeout;

            verify.CommandText = """
                RESTORE VERIFYONLY
                FROM DISK = @BackupPath
                WITH FILE = 1, CHECKSUM, STOP_ON_ERROR;
                """;

            AddPathParameter(verify, path);

            await verify.ExecuteNonQueryAsync(
                cancellationToken);
        }

        await using (var sessions = connection.CreateCommand())
        {
            sessions.CommandTimeout = 30;

            sessions.CommandText = """
                SELECT COUNT_BIG(*)
                FROM sys.dm_exec_sessions AS s
                LEFT JOIN sys.dm_exec_requests AS r
                    ON s.session_id = r.session_id
                WHERE s.session_id <> @@SPID
                  AND s.is_user_process = 1
                  AND (
                      s.database_id = DB_ID(@DatabaseName)
                      OR r.database_id = DB_ID(@DatabaseName)
                  );
                """;

            sessions.Parameters.Add(
                "@DatabaseName",
                SqlDbType.NVarChar,
                128).Value = _connectionFactory.DatabaseName;

            var activeSessionCount = Convert.ToInt64(
                await sessions.ExecuteScalarAsync(
                    cancellationToken));

            if (activeSessionCount != 0)
            {
                throw new InvalidOperationException(
                    "Database restoration requires exclusive access. " +
                    "Other database sessions are still connected.");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        var databaseIdentifier = QuoteIdentifier(
            _connectionFactory.DatabaseName);

        await using var restore = connection.CreateCommand();

        restore.CommandTimeout = 0;

        restore.CommandText = $"""
            RESTORE DATABASE {databaseIdentifier}
            FROM DISK = @BackupPath
            WITH
                FILE = 1,
                REPLACE,
                RECOVERY,
                CHECKSUM,
                STOP_ON_ERROR,
                STATS = 10;
            """;

        AddPathParameter(restore, path);

        cancellationToken.ThrowIfCancellationRequested();

        var finalRestoreRecord =
            _offlineRestoreJournal.Inspect();

        if (finalRestoreRecord is null ||
            finalRestoreRecord != restoreRecord)
        {
            throw new InvalidOperationException(
                "The restore journal changed before " +
                "SQL database execution.");
        }

        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_OFFLINE_RESTORE_MODE") != "1" ||
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_ISOLATED_RESTORE_TEST") != "1")
        {
            throw new InvalidOperationException(
                "Restore execution permissions changed " +
                "before SQL database execution.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        await restore.ExecuteNonQueryAsync(
            CancellationToken.None);
    }

    private async Task ValidateTargetDatabaseAsync(
        SqlConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command =
            connection.CreateCommand();

        command.CommandTimeout = 30;

        command.CommandText = """
            SELECT
                database_id,
                state_desc,
                source_database_id
            FROM sys.databases
            WHERE name = @DatabaseName;
            """;

        command.Parameters.Add(
            "@DatabaseName",
            SqlDbType.NVarChar,
            128).Value = _connectionFactory.DatabaseName;

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The target database does not exist " +
                "or is not accessible.");
        }

        if (reader.GetInt32(0) <= 4)
        {
            throw new InvalidOperationException(
                "System database backups are not permitted.");
        }

        if (!string.Equals(
                reader.GetString(1),
                "ONLINE",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The target database is not online.");
        }

        if (!reader.IsDBNull(2))
        {
            throw new InvalidOperationException(
                "Database snapshots are not supported.");
        }
    }

    private async Task<SqlBackupMetadata> ReadMetadataCoreAsync(
        SqlConnection connection,
        string path,
        CancellationToken cancellationToken)
    {
        await using var command =
            connection.CreateCommand();

        command.CommandTimeout =
            _verificationTimeout;

        command.CommandText = """
        RESTORE HEADERONLY
        FROM DISK = @BackupPath;
        """;

        AddPathParameter(command, path);

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidDataException(
                "The SQL backup does not contain a valid header.");
        }

        var metadata = new SqlBackupMetadata
        {
            DatabaseName =
                SqlBackupMetadataReader.ReadString(
                    reader,
                    "DatabaseName"),

            ServerName =
                SqlBackupMetadataReader.ReadNullableString(
                    reader,
                    "ServerName"),

            BackupType =
                SqlBackupMetadataReader.ReadInt32(
                    reader,
                    "BackupType"),

            Position =
                SqlBackupMetadataReader.ReadInt32(
                    reader,
                    "Position"),

            BackupSetGuid =
                SqlBackupMetadataReader.ReadGuid(
                    reader,
                    "BackupSetGUID"),

            BackupStartDate =
                SqlBackupMetadataReader.ReadDateTime(
                    reader,
                    "BackupStartDate"),

            BackupFinishDate =
                SqlBackupMetadataReader.ReadDateTime(
                    reader,
                    "BackupFinishDate"),

            BackupSizeBytes =
                SqlBackupMetadataReader.ReadBackupSize(
                    reader,
                    "BackupSize"),

            HasBackupChecksums =
                SqlBackupMetadataReader.ReadBoolean(
                    reader,
                    "HasBackupChecksums"),

            IsCopyOnly =
                SqlBackupMetadataReader.ReadBoolean(
                    reader,
                    "IsCopyOnly"),

            IsDamaged =
                SqlBackupMetadataReader.ReadBoolean(
                    reader,
                    "IsDamaged"),

            SoftwareVersionMajor =
                SqlBackupMetadataReader.ReadInt32(
                    reader,
                    "SoftwareVersionMajor"),

            SoftwareVersionMinor =
                SqlBackupMetadataReader.ReadInt32(
                    reader,
                    "SoftwareVersionMinor"),

            SoftwareVersionBuild =
                SqlBackupMetadataReader.ReadInt32(
                    reader,
                    "SoftwareVersionBuild")
        };

        if (await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidDataException(
                "Multiple backup sets are not supported.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        return metadata;
    }

    private void ValidateMetadata(SqlBackupMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        if (!string.Equals(
                metadata.DatabaseName,
                _connectionFactory.DatabaseName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "The backup belongs to a different database.");
        }

        if (metadata.BackupType != 1)
        {
            throw new InvalidDataException(
                "Only full database backups are supported.");
        }

        if (metadata.Position != 1)
        {
            throw new InvalidDataException(
                "Unexpected SQL backup set position.");
        }

        if (metadata.BackupSetGuid == Guid.Empty)
        {
            throw new InvalidDataException(
                "The SQL backup set identity is missing or invalid.");
        }

        if (!metadata.HasBackupChecksums)
        {
            throw new InvalidDataException(
                "The SQL backup does not contain backup checksums.");
        }

        if (!metadata.IsCopyOnly)
        {
            throw new InvalidDataException(
                "The SQL backup is not a COPY_ONLY backup.");
        }

        if (metadata.IsDamaged)
        {
            throw new InvalidDataException(
                "The SQL backup is marked as damaged.");
        }

        if (metadata.BackupSizeBytes <= 0 ||
            decimal.Truncate(metadata.BackupSizeBytes) !=
            metadata.BackupSizeBytes)
        {
            throw new InvalidDataException(
                "Invalid SQL backup size.");
        }

        if (metadata.BackupStartDate == DateTime.MinValue ||
            metadata.BackupFinishDate == DateTime.MinValue)
        {
            throw new InvalidDataException(
                "Invalid SQL backup date metadata.");
        }

        if (metadata.BackupFinishDate <
            metadata.BackupStartDate)
        {
            throw new InvalidDataException(
                "The SQL backup finish date precedes " +
                "its start date.");
        }

        if (metadata.SoftwareVersionMajor <= 0 ||
            metadata.SoftwareVersionMinor < 0 ||
            metadata.SoftwareVersionBuild < 0)
        {
            throw new InvalidDataException(
                "Invalid SQL Server version metadata.");
        }
    }

    private static void AddPathParameter(
        SqlCommand command,
        string path)
    {
        command.Parameters.Add(
            "@BackupPath",
            SqlDbType.NVarChar,
            -1).Value = path;
    }

    private static string QuoteIdentifier(string identifier)
    {
        return "[" +
               identifier.Replace("]", "]]") +
               "]";
    }
}