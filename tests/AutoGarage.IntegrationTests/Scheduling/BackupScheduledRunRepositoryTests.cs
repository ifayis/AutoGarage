
using AutoGarage.Infrastructure.Backups.Scheduling;
using AutoGarage.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Scheduling;

public sealed class BackupScheduledRunRepositoryTests
{

    [Fact]
    public async Task TryClaimAsync_ConcurrentWorkers_OnlyOneSucceeds()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_SCHEDULER_TEST_CONNECTION");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Scheduler test connection is required.");
        }

        var parsed = new SqlConnectionStringBuilder(
            connectionString);

        if (!string.Equals(
            parsed.InitialCatalog,
            "AutoGarageSchedulerTestDb",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Dedicated scheduler test database required.");
        }

        var options =
            new DbContextOptionsBuilder<AutoGarageDbContext>()
                .UseSqlServer(connectionString)
                .Options;

        Guid runId = Guid.Empty;

        try
        {
            await using (var setup =
                new AutoGarageDbContext(options))
            {
                var repository =
                    new BackupScheduledRunRepository(setup);

                var occurrence = DateTime.SpecifyKind(
                    new DateTime(2026, 1, 1).AddTicks(
                        Random.Shared.Next(1, 10_000_000)),
                    DateTimeKind.Utc);

                var created =
                    await repository.CreatePendingAsync(
                        occurrence);

                runId = created.BackupScheduledRunId;
            }

            async Task<Guid?> ClaimAsync()
            {
                await using var context =
                    new AutoGarageDbContext(options);

                var repository =
                    new BackupScheduledRunRepository(context);

                return await repository.TryClaimWithReservationAsync(
                    runId,
                    DateTime.UtcNow);
            }

            var claims = await Task.WhenAll(
                Task.Run(ClaimAsync),
                Task.Run(ClaimAsync));

            var winner = Assert.Single(
                claims.Where(x => x.HasValue));

            Assert.NotEqual(Guid.Empty, winner.Value);

            await using (var verification =
                new AutoGarageDbContext(options))
            {
                var stored =
                    await verification.BackupScheduledRuns
                        .AsNoTracking()
                        .SingleAsync(x =>
                            x.BackupScheduledRunId == runId);

                Assert.Equal("Running", stored.Status);
                Assert.NotNull(stored.StartedAtUtc);
                Assert.Null(stored.CompletedAtUtc);
                Assert.Null(stored.BackupHistoryId);

                Assert.Equal(
                    winner.Value,
                    stored.IntendedBackupHistoryId);
            }
        }
        finally
        {
            if (runId != Guid.Empty)
            {
                await using var cleanup =
                    new AutoGarageDbContext(options);

                await cleanup.BackupScheduledRuns
                    .Where(x =>
                        x.BackupScheduledRunId == runId)
                    .ExecuteDeleteAsync();
            }
        }
    }


    [Fact]
    public async Task TryCompleteAsync_RejectsMissingBackup()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "AUTOGARAGE_SCHEDULER_TEST_CONNECTION");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Dedicated scheduler test connection is required.");
        }

        var parsed = new SqlConnectionStringBuilder(connectionString);

        if (!string.Equals(
            parsed.InitialCatalog,
            "AutoGarageSchedulerTestDb",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Production database access is prohibited.");
        }

        var options = new DbContextOptionsBuilder<AutoGarageDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        Guid runId = Guid.Empty;

        try
        {
            await using (var context = new AutoGarageDbContext(options))
            {
                var repository = new BackupScheduledRunRepository(context);

                var occurrence = DateTime.SpecifyKind(
                    new DateTime(2026, 1, 2).AddTicks(
                        Random.Shared.Next(1, 10_000_000)),
                    DateTimeKind.Utc);

                var run = await repository.CreatePendingAsync(occurrence);
                runId = run.BackupScheduledRunId;

                var claimed = await repository.TryClaimAsync(
                    runId,
                    DateTime.UtcNow);

                Assert.True(claimed);
            }

            await using (var context = new AutoGarageDbContext(options))
            {
                var repository = new BackupScheduledRunRepository(context);

                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => repository.TryCompleteAsync(
                        runId,
                        Guid.NewGuid(),
                        DateTime.UtcNow));
            }

            await using (var verify = new AutoGarageDbContext(options))
            {
                var stored = await verify.BackupScheduledRuns
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.BackupScheduledRunId == runId);

                Assert.Equal("Running", stored.Status);
                Assert.Null(stored.CompletedAtUtc);
                Assert.Null(stored.BackupHistoryId);
            }
        }
        finally
        {
            if (runId != Guid.Empty)
            {
                await using var cleanup =
                    new AutoGarageDbContext(options);

                await cleanup.BackupScheduledRuns
                    .Where(x => x.BackupScheduledRunId == runId)
                    .ExecuteDeleteAsync();
            }
        }
    }


    [Fact]
    public async Task GetUnresolvedAsync_ReturnsRunningRecord()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "AUTOGARAGE_SCHEDULER_TEST_CONNECTION");

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Scheduler test connection is required.");

        var parsed = new SqlConnectionStringBuilder(
            connectionString);

        if (!string.Equals(
            parsed.InitialCatalog,
            "AutoGarageSchedulerTestDb",
            StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Dedicated scheduler test database required.");

        var options =
            new DbContextOptionsBuilder<AutoGarageDbContext>()
                .UseSqlServer(connectionString)
                .Options;

        var runId = Guid.Empty;

        try
        {
            await using (var context =
                new AutoGarageDbContext(options))
            {
                var repository =
                    new BackupScheduledRunRepository(context);

                var occurrence = DateTime.SpecifyKind(
                    new DateTime(2026, 1, 3).AddTicks(
                        Random.Shared.Next(1, 10_000_000)),
                    DateTimeKind.Utc);

                var run = await repository.CreatePendingAsync(
                    occurrence);

                runId = run.BackupScheduledRunId;

                Assert.True(await repository.TryClaimAsync(
                    runId,
                    DateTime.UtcNow));
            }

            await using (var context =
                new AutoGarageDbContext(options))
            {
                var repository =
                    new BackupScheduledRunRepository(context);

                var unresolved =
                    await repository.GetUnresolvedAsync();

                var matching = Assert.Single(
                    unresolved.Where(x =>
                        x.BackupScheduledRunId == runId));

                Assert.Equal("Running", matching.Status);
                Assert.NotNull(matching.IntendedBackupHistoryId);
                Assert.NotEqual(
                    Guid.Empty,
                    matching.IntendedBackupHistoryId.Value);
                Assert.Null(matching.CompletedAtUtc);
                Assert.Null(matching.BackupHistoryId);
            }
        }
        finally
        {
            if (runId != Guid.Empty)
            {
                await using var cleanup =
                    new AutoGarageDbContext(options);

                await cleanup.BackupScheduledRuns
                    .Where(x =>
                        x.BackupScheduledRunId == runId)
                    .ExecuteDeleteAsync();
            }
        }
    }
}
