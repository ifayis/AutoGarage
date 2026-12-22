
using AutoGarage.Infrastructure.Backups.Scheduling;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Scheduling;

public sealed class BackupScheduleCalculatorTests
{
    [Fact]
    public void NextOccurrence_BeforeScheduledTime_UsesToday()
    {
        var now = new DateTimeOffset(
            2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

        var next = BackupScheduleCalculator.GetNextOccurrence(
            now,
            new TimeOnly(21, 0),
            "Asia/Muscat");

        Assert.Equal(
            new DateTimeOffset(
                2026, 12, 21, 17, 0, 0, TimeSpan.Zero),
            next);
    }

    [Fact]
    public void NextOccurrence_AfterScheduledTime_UsesTomorrow()
    {
        var now = new DateTimeOffset(
            2026, 12, 21, 18, 0, 0, TimeSpan.Zero);

        var next = BackupScheduleCalculator.GetNextOccurrence(
            now,
            new TimeOnly(21, 0),
            "Asia/Muscat");

        Assert.Equal(
            new DateTimeOffset(
                2026, 12, 22, 17, 0, 0, TimeSpan.Zero),
            next);
    }

    [Fact]
    public void NextOccurrence_ExactlyAtScheduledTime_UsesTomorrow()
    {
        var now = new DateTimeOffset(
            2026, 12, 21, 17, 0, 0, TimeSpan.Zero);

        var next = BackupScheduleCalculator.GetNextOccurrence(
            now,
            new TimeOnly(21, 0),
            "Asia/Muscat");

        Assert.Equal(
            new DateTimeOffset(
                2026, 12, 22, 17, 0, 0, TimeSpan.Zero),
            next);
    }

    [Fact]
    public void OmanScheduledTime_ConvertsToCorrectUtc()
    {
        var occurrence =
            BackupScheduleCalculator.GetOccurrenceForDate(
                new DateOnly(2026, 12, 21),
                new TimeOnly(21, 0),
                "Asia/Muscat");

        Assert.Equal(
            new DateTimeOffset(
                2026, 12, 21, 17, 0, 0, TimeSpan.Zero),
            occurrence);
    }

    [Fact]
    public void MissingTimeZone_IsRejected()
    {
        Assert.Throws<ArgumentException>(() =>
            BackupScheduleCalculator.GetNextOccurrence(
                DateTimeOffset.UtcNow,
                new TimeOnly(21, 0),
                ""));
    }
}
