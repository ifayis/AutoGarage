
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;
using AutoGarage.Infrastructure.Backups;
using AutoGarage.Infrastructure.Data;
using AutoGarage.Infrastructure.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class BackupCatalogPersistenceTests
{
    private const string TestDatabase =
        "AutoGarage_BackupCatalogTests";

    private const string ConnectionString =
        @"Server=localhost\SQLEXPRESS;" +
        "Database=AutoGarage_BackupCatalogTests;" +
        "Integrated Security=True;" +
        "TrustServerCertificate=True;";

    private static AutoGarageDbContext CreateContext()
    {
        var builder = new SqlConnectionStringBuilder(
            ConnectionString);

        if (!string.Equals(
            builder.InitialCatalog,
            TestDatabase,
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Catalog test database mismatch.");
        }

        var options =
            new DbContextOptionsBuilder<AutoGarageDbContext>()
                .UseSqlServer(ConnectionString)
                .Options;

        return new AutoGarageDbContext(options);
    }

    private static BackupCatalogService CreateCatalog(
        AutoGarageDbContext context)
    {
        var repository =
            new BackupHistoryRepository(context);

        return new BackupCatalogService(
            repository, context);
    }

    [Fact]
    public async Task Catalog_InsertUpdateAndRead_PersistsInSqlServer()
    {
        if (Environment.GetEnvironmentVariable(
                "AUTOGARAGE_RUN_CATALOG_TESTS") != "1")
        {
            return;
        }

        var id = Guid.NewGuid();
        var started = DateTime.UtcNow;

        await using (var context = CreateContext())
        {
            if (!await context.Database.CanConnectAsync())
                throw new InvalidOperationException(
                    "Catalog test database is unavailable.");

            var catalog = CreateCatalog(context);

            await catalog.UpsertAsync(new BackupHistory
            {
                BackupHistoryId = id,
                BackupFileName =
                    $"{id:N}.agbackup",
                BackupType = BackupType.Manual.ToString(),
                BackupStartedAt = started,
                Status = BackupStatus.InProgress.ToString(),
                IsSuccessful = false,
                IncludesDatabase = true,
                IsEncrypted = false,
                IsVerified = false
            });
        }

        await using (var context = CreateContext())
        {
            var catalog = CreateCatalog(context);

            var history = await catalog.GetByIdAsync(id);

            Assert.NotNull(history);
            Assert.Equal(
                BackupStatus.InProgress.ToString(),
                history.Status);

            history.Status =
                BackupStatus.Completed.ToString();
            history.IsSuccessful = true;
            history.IsEncrypted = true;
            history.IsVerified = true;
            history.VerifiedAt = DateTime.UtcNow;
            history.BackupCompletedAt = DateTime.UtcNow;
            history.FileSizeBytes = 1024;
            history.Sha256Checksum = new string('a', 64);
            history.UpdatedAt = DateTime.UtcNow;

            await catalog.UpsertAsync(history);
        }

        await using (var context = CreateContext())
        {
            var catalog = CreateCatalog(context);

            var history = await catalog.GetByIdAsync(id);

            Assert.NotNull(history);
            Assert.Equal(
                BackupStatus.Completed.ToString(),
                history.Status);

            Assert.True(history.IsSuccessful);
            Assert.True(history.IsEncrypted);
            Assert.True(history.IsVerified);
            Assert.Equal(1024L, history.FileSizeBytes);

            var all = await catalog.GetAllAsync();

            Assert.Contains(all,
                x => x.BackupHistoryId == id);
        }

    }
}
