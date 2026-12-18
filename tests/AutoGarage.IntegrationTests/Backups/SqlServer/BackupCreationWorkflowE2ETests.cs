using System.Security.Cryptography;
using AutoGarage.Application.Features.Backups;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Infrastructure.Backups.Storage;
using Microsoft.Extensions.Configuration;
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

    [Fact]
    public async Task FullWorkflow_CreatesEncryptedBackupAndFinalizes()
    {
        Assert.True(OperatingSystem.IsWindows());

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
        var catalog = new InMemoryBackupCatalog();
        var integrity = new BackupFileIntegrityService();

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
            options);

        var workflow = new BackupCreationWorkflow(
            packageCreation,
            finalizer);


        BackupOperationResponse result;

        try
        {
            result = await workflow.CreateAsync(
                new CreateBackupRequest
                {
                    IsProtected = true
                });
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
            BackupStatus.Completed.ToString(),
            history.Status);
        Assert.True(history.IsSuccessful);
        Assert.True(history.IsEncrypted);
        Assert.True(history.IsVerified);
        Assert.True(history.IncludesDatabase);
        Assert.NotNull(history.BackupCompletedAt);
        Assert.NotNull(history.Sha256Checksum);
        Assert.True(history.FileSizeBytes > 0);

        var packagePath = Path.Combine(
            options.PackageDirectory,
            $"{result.BackupHistoryId:N}" +
            BackupStorageOptions.PackageExtension);

        Assert.True(File.Exists(packagePath));

        // Verify package can also be opened with the
        // independent recovery-passphrase path.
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
    }
}
