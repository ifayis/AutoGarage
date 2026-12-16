using System.Data;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

[Collection("SqlServerBackup")]
[Trait("Category", "SqlServerBackup")]
public sealed class SqlServerBackupIntegrationTests
{
    [Fact]
    public async Task SQL16_NativeFullBackup_IsCreated()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await context.Service.CreateFullBackupAsync(path);

        Assert.True(File.Exists(path));

        Assert.True(
            new FileInfo(path).Length > 0);
    }

    [Fact]
    public async Task SQL17_ValidBackup_PassesSqlVerification()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await context.Service.CreateFullBackupAsync(path);

        await context.Service.VerifyAsync(path);
    }
    
    [Fact]
    public async Task SQL18_BackupMetadata_IsCorrect()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await context.Service.CreateFullBackupAsync(path);

        var metadata =
            await context.Service.ReadMetadataAsync(path);

        Assert.Equal(
            SqlBackupTestContext.TestDatabaseName,
            metadata.DatabaseName);

        Assert.Equal(1, metadata.BackupType);

        Assert.Equal(1, metadata.Position);

        Assert.True(metadata.HasBackupChecksums);

        Assert.False(metadata.IsDamaged);

        Assert.True(metadata.BackupSizeBytes > 0);

        Assert.True(
            metadata.BackupFinishDate >=
            metadata.BackupStartDate);

        Assert.Equal(
            16,
            metadata.SoftwareVersionMajor);
    }

    [Fact]
    public async Task SQL19_Backup_IsCopyOnly()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await context.Service.CreateFullBackupAsync(path);

        var metadata =
            await context.Service.ReadMetadataAsync(path);

        Assert.True(metadata.IsCopyOnly);

        Assert.True(metadata.HasBackupChecksums);
    }

    [Fact]
    public async Task SQL20_TruncatedBackup_IsRejected()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await context.Service.CreateFullBackupAsync(path);

        await context.Service.VerifyAsync(path);

        using (var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Write,
            FileShare.None))
        {
            stream.SetLength(
                Math.Max(1, stream.Length / 2));
        }

        var exception = await Record.ExceptionAsync(() =>
            context.Service.VerifyAsync(path));

        Assert.NotNull(exception);

        Assert.True(
            exception is SqlException or InvalidDataException,
            $"Unexpected exception type: " +
            $"{exception.GetType().FullName}. " +
            $"Message: {exception.Message}");

        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task SQL21_DifferentDatabaseMetadata_IsRejected()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await context.Service.CreateFullBackupAsync(path);

        var configuration =
            SqlBackupTestContext.CreateConfiguration(
                @"Server=localhost\SQLEXPRESS;" +
                "Database=AutoGarage_BackupTests_Other;" +
                "Integrated Security=True;" +
                "TrustServerCertificate=True;");

        var differentFactory =
            new SqlBackupConnectionFactory(
                configuration,
                context.SqlOptions);

        var differentService =
            new SqlServerBackupService(
                differentFactory,
                context.PathValidator,
                context.SqlOptions);

        // No backup or modification is performed
        // against the alternative database.

        var exception =
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                differentService.VerifyAsync(path));

        Assert.Contains(
            "different database",
            exception.Message);
    }

    [Fact]
    public async Task SQL22_BackupWithoutChecksum_IsRejected()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        // Intentionally bypass the normal backup service
        // to generate an invalid-for-AutoGarage test backup.

        await using (var connection =
            await context.ConnectionFactory.OpenAsync())
        {
            await using var command =
                connection.CreateCommand();

            command.CommandTimeout = 120;

            command.CommandText = """
                BACKUP DATABASE [AutoGarage_BackupTests]
                TO DISK = @BackupPath
                WITH COPY_ONLY, INIT, NO_CHECKSUM;
                """;

            command.Parameters.Add(
                "@BackupPath",
                SqlDbType.NVarChar,
                -1).Value = path;

            await command.ExecuteNonQueryAsync();
        }

        Assert.True(File.Exists(path));

        var exception =
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                context.Service.VerifyAsync(path));

        Assert.Contains(
            "checksums",
            exception.Message);
    }

    [Fact]
    public async Task SQL36_ManagementConnection_UsesMaster()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        await using var connection =
            await context.ConnectionFactory.OpenAsync();

        await using var command =
            connection.CreateCommand();

        command.CommandText = "SELECT DB_NAME();";

        var databaseName =
            Convert.ToString(
                await command.ExecuteScalarAsync());

        Assert.Equal("master", databaseName);

        Assert.Equal(
            SqlBackupTestContext.TestDatabaseName,
            context.ConnectionFactory.DatabaseName);
    }

    [Fact]
    public async Task SQL37_Backup_DoesNotChangeTestRecords()
    {
        await using var context =
            new SqlBackupTestContext();

        await context.EnsureTestDatabaseAsync();

        var path = context.NewBackupPath();

        await context.Service.CreateFullBackupAsync(path);

        await context.Service.VerifyAsync(path);

        await context.EnsureTestDatabaseAsync();
    }
}