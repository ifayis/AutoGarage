
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Backups.Scheduling;
using AutoGarage.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Scheduling;

public sealed class BackupScheduledRecoveryInspectorTests
{
    [Fact]
    public async Task InspectAsync_RunningWithoutHistory_RequiresReview()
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
                "Only the dedicated scheduler test database is allowed.");
        }

        var options =
            new DbContextOptionsBuilder<AutoGarageDbContext>()
                .UseSqlServer(connectionString)
                .Options;

        var runId = Guid.NewGuid();
        var intendedId = Guid.NewGuid();

        var scheduledAt = new DateTime(
            2026, 1, 5, 0, 0, 0, DateTimeKind.Utc)
            .AddTicks(Random.Shared.Next(1, 10_000_000));

        try
        {
            await using (var setup =
                new AutoGarageDbContext(options))
            {
                var existingRunning =
                    await setup.BackupScheduledRuns
                        .AnyAsync(x => x.Status == "Running");

                if (existingRunning)
                {
                    throw new InvalidOperationException(
                        "Unresolved Running records already exist " +
                        "in the test database. Investigate first.");
                }

                setup.BackupScheduledRuns.Add(
                    new BackupScheduledRun
                    {
                        BackupScheduledRunId = runId,
                        ScheduledAtUtc = scheduledAt,
                        StartedAtUtc = DateTime.UtcNow,
                        IntendedBackupHistoryId = intendedId,
                        Status = "Running",
                        CreatedAtUtc = DateTime.UtcNow
                    });

                await setup.SaveChangesAsync();
            }

            await using (var inspection =
                new AutoGarageDbContext(options))
            {
                var inspector =
                    new BackupScheduledRecoveryInspector(inspection);

                var assessments = await inspector.InspectAsync();

                var assessment = Assert.Single(
                    assessments.Where(x =>
                        x.ScheduledRunId == runId));

                Assert.Equal(
                    "MissingBackupHistory",
                    assessment.Classification);

                Assert.Equal(
                    intendedId,
                    assessment.IntendedBackupHistoryId);

                Assert.True(assessment.RequiresManualReview);
            }

            await using (var verification =
                new AutoGarageDbContext(options))
            {
                var stored =
                    await verification.BackupScheduledRuns
                        .AsNoTracking()
                        .SingleAsync(x =>
                            x.BackupScheduledRunId == runId);

                Assert.Equal("Running", stored.Status);
                Assert.Null(stored.CompletedAtUtc);
                Assert.Null(stored.BackupHistoryId);
                Assert.Equal(
                    intendedId,
                    stored.IntendedBackupHistoryId);
            }
        }
        finally
        {
            await using var cleanup =
                new AutoGarageDbContext(options);

            await cleanup.BackupScheduledRuns
                .Where(x => x.BackupScheduledRunId == runId)
                .ExecuteDeleteAsync();
        }
    }
}
