
using AutoGarage.Infrastructure.Backups.Scheduling;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.Scheduling;

public sealed class BackupSchedulerPolicyTests
{
    [Fact]
    public void DueOccurrencePolicy_HandlesNormalAndMissedRuns()
    {
        var scheduled = new DateTimeOffset(
            2026, 12, 21, 17, 0, 0, TimeSpan.Zero);

        var beforeSchedule = scheduled.AddMinutes(-10);
        var afterSchedule = scheduled.AddMinutes(1);

        Assert.True(
            BackupSchedulerHostedService.ShouldExecuteOccurrence(
                scheduled,
                afterSchedule,
                beforeSchedule,
                allowMissed: false));

        Assert.False(
            BackupSchedulerHostedService.ShouldExecuteOccurrence(
                scheduled,
                afterSchedule,
                afterSchedule,
                allowMissed: false));

        Assert.True(
            BackupSchedulerHostedService.ShouldExecuteOccurrence(
                scheduled,
                afterSchedule,
                afterSchedule,
                allowMissed: true));

        Assert.False(
            BackupSchedulerHostedService.ShouldExecuteOccurrence(
                scheduled,
                beforeSchedule,
                beforeSchedule,
                allowMissed: true));
    }
}
