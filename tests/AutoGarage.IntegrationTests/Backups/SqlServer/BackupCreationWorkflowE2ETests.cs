using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Scheduling;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Infrastructure.Backups.Storage;
using AutoGarage.Infrastructure.Data;
using AutoGarage.Infrastructure.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

[Collection("SqlServerBackup")]
public sealed class BackupCreationWorkflowE2ETests
{
    private const string TestDatabase =
        "AutoGarage_BackupTests";

    private const string ConnectionString =
        @"Server=localhost\SQLEXPRESS;" +
        "Database=AutoGarage_BackupTests;" +
        "Integrated Security=True;" +
        "TrustServerCertificate=True;";


    private const string CatalogDatabase =
        "AutoGarage_BackupCatalogTests";

    private const string CatalogConnectionString =
        @"Server=localhost\SQLEXPRESS;" +
        "Database=AutoGarage_BackupCatalogTests;" +
        "Integrated Security=True;" +
        "TrustServerCertificate=True;";

    private static AutoGarageDbContext CreateCatalogContext()
    {
        var builder = new SqlConnectionStringBuilder(
            CatalogConnectionString);

        if (!string.Equals(
            builder.InitialCatalog,
            CatalogDatabase,
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Catalog integration database mismatch.");
        }

        var options =
            new DbContextOptionsBuilder<AutoGarageDbContext>()
                .UseSqlServer(CatalogConnectionString)
                .Options;

        return new AutoGarageDbContext(options);
    }


    [Fact]
    public async Task FullWorkflow_CreatesEncryptedBackupAndFinalizes()
    {
        Assert.True(OperatingSystem.IsWindows());

        var testScheduledMode =
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_TEST_SCHEDULED_WORKFLOW") == "1";

        var useEfCatalog =
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_E2E_USE_EF_CATALOG") == "1";

        if (testScheduledMode && !useEfCatalog)
        {
            throw new InvalidOperationException(
                "Scheduled ledger integration requires the EF Core test catalog.");
        }

        if (useEfCatalog &&
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_RUN_CATALOG_TESTS") != "1")
        {
            throw new InvalidOperationException(
                "EF catalog integration requires explicit opt-in.");
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:AutoGarageDb"] =
                        ConnectionString
                })
            .Build();

        var sqlOptions = new SqlServerBackupOptions
        {
            BackupCommandTimeoutSeconds = 120,
            VerificationCommandTimeoutSeconds = 120,
            ConnectionTimeoutSeconds = 15
        };

        var factory = new SqlBackupConnectionFactory(
            configuration, sqlOptions);

        Assert.Equal(TestDatabase, factory.DatabaseName);


        var testBase = Path.GetFullPath(
            @"C:\AutoGarage-BackupE2E-Test");

        var configuredRoot =
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_BACKUP_E2E_ROOT");

        if (string.IsNullOrWhiteSpace(configuredRoot) ||
            !Path.IsPathFullyQualified(configuredRoot))
        {
            throw new InvalidOperationException(
                "Set AUTOGARAGE_BACKUP_E2E_ROOT to a " +
                "pre-provisioned, isolated test directory.");
        }

        var root = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(configuredRoot));

        var parent = Path.TrimEndingDirectorySeparator(
            Path.GetDirectoryName(root)
            ?? throw new InvalidOperationException(
                "Test root has no parent directory."));

        if (!string.Equals(
                parent,
                testBase,
                StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParseExact(
                Path.GetFileName(root), "N", out _))
        {
            throw new InvalidOperationException(
                "E2E storage must be a GUID-named direct child " +
                "of the dedicated test base.");
        }

        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException(
                "Provision the E2E test directory first.");
        }

        if (Directory.EnumerateFileSystemEntries(
                root, "*", SearchOption.AllDirectories)
            .Any(path => (File.GetAttributes(path) &
                          FileAttributes.ReparsePoint) != 0))
        {
            throw new IOException(
                "E2E test storage contains a reparse point.");
        }

        var options = new BackupStorageOptions
        {
            RootDirectory = root
        };

        var recoveryDirectory = Path.Combine(
            options.CatalogDirectory,
            "Recovery");

        Directory.CreateDirectory(options.SqlStagingDirectory);
        Directory.CreateDirectory(options.PackageDirectory);
        Directory.CreateDirectory(options.KeyDirectory);
        Directory.CreateDirectory(recoveryDirectory);

        var paths = new SqlBackupPathValidator(options);

        var journal = new SqlBackupRecoveryJournal(
            recoveryDirectory);

        var gate = new SqlBackupRecoveryGate(
            journal,
            new SqlStagingRecoveryInspector(
                options.SqlStagingDirectory));


        try
        {
            gate.RequireSafeToStart();
        }
        catch (Exception ex)
        {
            Console.WriteLine("E2E_ROOT=" + root);
            Console.WriteLine("GATE_EXCEPTION=" + ex);

            foreach (var journalEntry in journal.Inspect())
            {
                Console.WriteLine(
                    $"Operation={journalEntry.OperationId}, " +
                    $"State={journalEntry.State}, " +
                    $"Database={journalEntry.DatabaseName}, " +
                    $"Backup={journalEntry.BackupFileName}");
            }

            throw;
        }

        var terminationGuard = new SqlBackupTerminationGuard(
            factory, sqlOptions);

        var sql = new SqlServerBackupService(
            factory,
            paths,
            sqlOptions,
            new SqlBackupCommandExecutor(),
            terminationGuard,
            journal,
            gate);

        var keys = new BackupRecoveryKeyService(
            options,
            new BackupKeyProtectionService());

        var passphrase = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));

        await keys.InitializeAsync(passphrase);

        Assert.True(keys.IsInitialized);

        var encryption = new BackupEncryptionService(keys);
        var storage = new BackupStorageService(options);
        var integrity = new BackupFileIntegrityService();

        await using var catalogContext = useEfCatalog
            ? CreateCatalogContext()
            : null;

        if (useEfCatalog)
        {
            if (!await catalogContext!.Database.CanConnectAsync())
            {
                throw new InvalidOperationException(
                    "EF Core catalog test database is unavailable.");
            }

            var pendingMigrations = await catalogContext.Database
                .GetPendingMigrationsAsync();

            if (pendingMigrations.Any())
            {
                throw new InvalidOperationException(
                    "Catalog test database has pending migrations.");
            }
        }

        IBackupCatalogService catalog = useEfCatalog
            ? new BackupCatalogService(
                new BackupHistoryRepository(catalogContext!),
                catalogContext!)
            : new InMemoryBackupCatalog();

        var packageCreation = new BackupPackageCreationService(
            sql,
            paths,
            encryption,
            storage,
            catalog,
            integrity,
            keys,
            options);

        var finalizer = new SqlBackupPackageFinalizer(
            journal,
            terminationGuard,
            catalog,
            storage,
            encryption,
            integrity,
            paths,
            options, factory);

        var workflow = new BackupCreationWorkflow(
            packageCreation,
            finalizer);

        BackupScheduledRunRepository? scheduledRuns = null;
        Guid? scheduledRunId = null;
        Guid? reservedBackupId = null;

        if (testScheduledMode)
        {
            scheduledRuns = new BackupScheduledRunRepository(
                catalogContext!);

            var occurrenceUtc = DateTime.UtcNow.AddMinutes(-1);

            var run = await scheduledRuns.CreatePendingAsync(
                occurrenceUtc);

            scheduledRunId = run.BackupScheduledRunId;

            Assert.Equal("Pending", run.Status);

            reservedBackupId =
                await scheduledRuns.TryClaimWithReservationAsync(
                    scheduledRunId.Value,
                    DateTime.UtcNow);

            Assert.True(reservedBackupId.HasValue);

            var duplicateClaim =
                await scheduledRuns.TryClaimWithReservationAsync(
                    scheduledRunId.Value,
                    DateTime.UtcNow);

            Assert.Null(duplicateClaim);
        }

        BackupOperationResponse result;

        try
        {
            var intendedBackupId =
                testScheduledMode
                    ? reservedBackupId!.Value
                    : Guid.NewGuid();

            result = testScheduledMode
                ? await workflow.CreateScheduledAsync(
                    new CreateBackupRequest
                    {
                        IsProtected = true
                    },
                    intendedBackupId)
                : await workflow.CreateAsync(
                    new CreateBackupRequest
                    {
                        IsProtected = true
                    });

            if (testScheduledMode)
            {
                Assert.Equal(
                    intendedBackupId,
                    result.BackupHistoryId);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("E2E_ROOT=" + root);
            Console.WriteLine("BACKUP_EXCEPTION=" + ex);

            Console.WriteLine("RECOVERY_RECORDS:");

            foreach (var recordEntry in journal.Inspect())
            {
                Console.WriteLine(
                    $"Operation={recordEntry.OperationId}, " +
                    $"State={recordEntry.State}, " +
                    $"Backup={recordEntry.BackupFileName}");
            }

            Console.WriteLine("STAGING_FILES:");

            foreach (var file in Directory.GetFiles(
                options.SqlStagingDirectory))
            {
                Console.WriteLine(
                    $"{Path.GetFileName(file)} " +
                    $"{new FileInfo(file).Length} bytes");
            }

            throw;
        }

        Assert.NotEqual(Guid.Empty, result.BackupHistoryId);
        Assert.Equal(BackupStatus.Completed, result.Status);
        Assert.Null(result.FailureCode);

        var history = await catalog.GetByIdAsync(
            result.BackupHistoryId);

        Assert.NotNull(history);

        Assert.Equal(
            testScheduledMode
                ? BackupType.Automatic.ToString()
                : BackupType.Manual.ToString(),
            history.BackupType);

        Assert.Equal(
            BackupStatus.Completed.ToString(),
            history.Status);
        Assert.True(history.IsSuccessful);
        Assert.True(history.IsEncrypted);
        Assert.True(history.IsVerified);
        Assert.True(history.IncludesDatabase);
        Assert.NotNull(history.BackupCompletedAt);
        Assert.NotNull(history.Sha256Checksum);
        Assert.True(history.FileSizeBytes > 0);


        if (testScheduledMode)
        {
            Assert.NotNull(scheduledRuns);
            Assert.True(scheduledRunId.HasValue);
            Assert.True(reservedBackupId.HasValue);

            var completed = await scheduledRuns.TryCompleteAsync(
                scheduledRunId.Value,
                result.BackupHistoryId,
                DateTime.UtcNow);

            Assert.True(completed);

            var duplicateCompletion =
                await scheduledRuns.TryCompleteAsync(
                    scheduledRunId.Value,
                    result.BackupHistoryId,
                    DateTime.UtcNow);

            Assert.False(duplicateCompletion);

            await using var verificationDb =
                CreateCatalogContext();

            var persistedRun =
                await verificationDb.BackupScheduledRuns
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.BackupScheduledRunId ==
                        scheduledRunId.Value);

            Assert.Equal("Completed", persistedRun.Status);

            Assert.Equal(
                reservedBackupId.Value,
                persistedRun.IntendedBackupHistoryId);

            Assert.Equal(
                result.BackupHistoryId,
                persistedRun.BackupHistoryId);

            Assert.NotNull(persistedRun.StartedAtUtc);
            Assert.NotNull(persistedRun.CompletedAtUtc);
            Assert.Null(persistedRun.FailureCode);

            var persistedHistory =
                await verificationDb.BackupHistories
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.BackupHistoryId ==
                        result.BackupHistoryId);

            Assert.Equal(
                BackupType.Automatic.ToString(),
                persistedHistory.BackupType);

            Assert.Equal(
                BackupStatus.Completed.ToString(),
                persistedHistory.Status);

            Assert.True(persistedHistory.IsSuccessful);
            Assert.True(persistedHistory.IsEncrypted);
            Assert.True(persistedHistory.IsVerified);
            Assert.True(persistedHistory.IsProtected);
        }

        if (useEfCatalog)
        {
            await using var verificationContext =
                CreateCatalogContext();

            var verificationCatalog = new BackupCatalogService(
                new BackupHistoryRepository(verificationContext),
                verificationContext);

            var persisted = await verificationCatalog.GetByIdAsync(
                result.BackupHistoryId);

            Assert.NotNull(persisted);

            Assert.Equal(
                BackupStatus.Completed.ToString(),
                persisted.Status);

            Assert.True(persisted.IsSuccessful);
            Assert.True(persisted.IsEncrypted);
            Assert.True(persisted.IsVerified);
            Assert.True(persisted.IncludesDatabase);

            Assert.NotNull(persisted.BackupCompletedAt);
            Assert.NotNull(persisted.Sha256Checksum);
            Assert.True(persisted.FileSizeBytes > 0);

            Assert.Equal(
                history.Sha256Checksum,
                persisted.Sha256Checksum);
        }


        var packagePath = Path.Combine(
            options.PackageDirectory,
            $"{result.BackupHistoryId:N}" +
            BackupStorageOptions.PackageExtension);

        Assert.True(File.Exists(packagePath));

        await using (var stored = await storage.OpenReadAsync(
            result.BackupHistoryId))
        {
            await encryption.DecryptAsync(
                stored,
                Stream.Null,
                recoveryPassphrase: passphrase);
        }

        var plaintextPath = paths.CreateBackupPath(
            result.BackupHistoryId);

        Assert.False(File.Exists(plaintextPath));

        var record = Assert.Single(journal.Inspect());

        Assert.Equal(
            SqlBackupJournalState.Finalized,
            record.State);

        Assert.Equal(
            Path.GetFileName(plaintextPath),
            record.BackupFileName);

        gate.RequireSafeToStart();


        if (useEfCatalog &&
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_TEST_FINALIZED_RECONCILIATION") == "1")
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => finalizer.ReconcileFinalizedAsync(
                    result.BackupHistoryId));

            await using (var interruptedContext =
                CreateCatalogContext())
            {
                var interruptedCatalog =
                    new BackupCatalogService(
                        new BackupHistoryRepository(
                            interruptedContext),
                        interruptedContext);

                var interruptedHistory =
                    await interruptedCatalog.GetByIdAsync(
                        result.BackupHistoryId);

                Assert.NotNull(interruptedHistory);

                Assert.Equal(
                    BackupStatus.Completed.ToString(),
                    interruptedHistory.Status);

                interruptedHistory.Status =
                    BackupStatus.InProgress.ToString();

                interruptedHistory.IsSuccessful = false;

                interruptedHistory.FailureCode =
                    "StagingFinalizationPending";

                interruptedHistory.BackupCompletedAt = null;

                interruptedHistory.UpdatedAt =
                    DateTime.UtcNow;

                await interruptedCatalog.UpsertAsync(
                    interruptedHistory);
            }

            await using (var checkContext =
                CreateCatalogContext())
            {
                var pendingHistory =
                    await checkContext.BackupHistories
                        .AsNoTracking()
                        .SingleAsync(x =>
                            x.BackupHistoryId ==
                            result.BackupHistoryId);

                Assert.Equal(
                    BackupStatus.InProgress.ToString(),
                    pendingHistory.Status);

                Assert.False(pendingHistory.IsSuccessful);

                Assert.Equal(
                    "StagingFinalizationPending",
                    pendingHistory.FailureCode);
            }

            var originalChecksum = history.Sha256Checksum!;

            try
            {
                await using (var tamperContext =
                    CreateCatalogContext())
                {
                    var tamperCatalog = new BackupCatalogService(
                        new BackupHistoryRepository(tamperContext),
                        tamperContext);

                    var pending = await tamperCatalog.GetByIdAsync(
                        result.BackupHistoryId);

                    Assert.NotNull(pending);

                    pending.Sha256Checksum = new string('0', 64);

                    await tamperCatalog.UpsertAsync(pending);
                }

                await using (var rejectionContext =
                    CreateCatalogContext())
                {
                    var rejectionCatalog = new BackupCatalogService(
                        new BackupHistoryRepository(rejectionContext),
                        rejectionContext);

                    var rejectionFinalizer =
                        new SqlBackupPackageFinalizer(
                            journal,
                            terminationGuard,
                            rejectionCatalog,
                            storage,
                            encryption,
                            integrity,
                            paths,
                            options, factory);

                    await Assert.ThrowsAsync<InvalidDataException>(
                        () => rejectionFinalizer.ReconcileFinalizedAsync(
                            result.BackupHistoryId));
                }

                await using (var verifyContext =
                    CreateCatalogContext())
                {
                    var pending = await verifyContext.BackupHistories
                        .AsNoTracking()
                        .SingleAsync(x =>
                            x.BackupHistoryId ==
                            result.BackupHistoryId);

                    Assert.Equal(
                        BackupStatus.InProgress.ToString(),
                        pending.Status);

                    Assert.False(pending.IsSuccessful);
                }

                Assert.True(File.Exists(packagePath));
                Assert.False(File.Exists(plaintextPath));

                Assert.Equal(
                    SqlBackupJournalState.Finalized,
                    Assert.Single(journal.Inspect()).State);
            }
            finally
            {
                await using var restoreContext =
                    CreateCatalogContext();

                var restoreCatalog = new BackupCatalogService(
                    new BackupHistoryRepository(restoreContext),
                    restoreContext);

                var pending = await restoreCatalog.GetByIdAsync(
                    result.BackupHistoryId);

                if (pending is not null)
                {
                    pending.Sha256Checksum = originalChecksum;
                    await restoreCatalog.UpsertAsync(pending);
                }
            }

            await using (var reconciliationContext =
                CreateCatalogContext())
            {
                var reconciliationCatalog =
                    new BackupCatalogService(
                        new BackupHistoryRepository(
                            reconciliationContext),
                        reconciliationContext);

                var reconciliationFinalizer =
                    new SqlBackupPackageFinalizer(
                        journal,
                        terminationGuard,
                        reconciliationCatalog,
                        storage,
                        encryption,
                        integrity,
                        paths,
                        options, factory);

                await reconciliationFinalizer.ReconcileFinalizedAsync(
                    result.BackupHistoryId);
            }

            await using (var finalContext =
                CreateCatalogContext())
            {
                var finalHistory =
                    await finalContext.BackupHistories
                        .AsNoTracking()
                        .SingleAsync(x =>
                            x.BackupHistoryId ==
                            result.BackupHistoryId);

                Assert.Equal(
                    BackupStatus.Completed.ToString(),
                    finalHistory.Status);

                Assert.True(finalHistory.IsSuccessful);

                Assert.True(finalHistory.IsEncrypted);
                Assert.True(finalHistory.IsVerified);
                Assert.True(finalHistory.IncludesDatabase);

                Assert.Null(finalHistory.FailureCode);

                Assert.NotNull(
                    finalHistory.BackupCompletedAt);

                Assert.Equal(
                    history.Sha256Checksum,
                    finalHistory.Sha256Checksum);
            }

            Assert.True(File.Exists(packagePath));

            Assert.False(File.Exists(plaintextPath));

            var finalRecord =
                Assert.Single(journal.Inspect());

            Assert.Equal(
                SqlBackupJournalState.Finalized,
                finalRecord.State);

            gate.RequireSafeToStart();


            await using (var repeatContext =
                CreateCatalogContext())
            {
                var repeatCatalog = new BackupCatalogService(
                    new BackupHistoryRepository(repeatContext),
                    repeatContext);

                var repeatFinalizer =
                    new SqlBackupPackageFinalizer(
                        journal,
                        terminationGuard,
                        repeatCatalog,
                        storage,
                        encryption,
                        integrity,
                        paths,
                        options, factory);

                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => repeatFinalizer.ReconcileFinalizedAsync(
                        result.BackupHistoryId));
            }

            Assert.True(File.Exists(packagePath));
            Assert.False(File.Exists(plaintextPath));

            var unchangedRecord =
                Assert.Single(journal.Inspect());

            Assert.Equal(
                SqlBackupJournalState.Finalized,
                unchangedRecord.State);

        }
    }
}
