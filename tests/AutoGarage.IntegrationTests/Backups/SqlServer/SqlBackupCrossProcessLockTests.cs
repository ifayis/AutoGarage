
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

[Collection("SqlServerBackup")]
public sealed class SqlBackupCrossProcessLockTests
{
    private static string NewMutexName()
    {
        return @"Global\AutoGarage.C75.Tests." +
               Guid.NewGuid().ToString("N");
    }

    [Fact]
    public async Task SQL126_Lock_CanBeAcquiredAndReleased()
    {
        var name = NewMutexName();

        using (var first =
            await SqlBackupCrossProcessLock.AcquireAsync(name))
        {
            Assert.NotNull(first);
        }

        using var second =
            await SqlBackupCrossProcessLock.AcquireAsync(name);

        Assert.NotNull(second);
    }

    [Fact]
    public async Task SQL127_SecondOwner_WaitsForFirstOwner()
    {
        var name = NewMutexName();

        using var first =
            await SqlBackupCrossProcessLock.AcquireAsync(name);

        var secondTask =
            SqlBackupCrossProcessLock.AcquireAsync(name);

        try
        {
            await Task.Delay(150);

            Assert.False(
                secondTask.IsCompleted,
                "Second operation acquired a held mutex.");
        }
        finally
        {
            first.Dispose();
        }

        using var second =
            await secondTask.WaitAsync(
                TimeSpan.FromSeconds(5));

        Assert.NotNull(second);
    }

    [Fact]
    public async Task SQL128_WaitingCancellation_DoesNotStealLock()
    {
        var name = NewMutexName();

        using var first =
            await SqlBackupCrossProcessLock.AcquireAsync(name);

        using var cancellation =
            new CancellationTokenSource();

        var waitingTask =
            SqlBackupCrossProcessLock.AcquireAsync(
                name,
                cancellation.Token);

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await waitingTask);

        var thirdTask =
            SqlBackupCrossProcessLock.AcquireAsync(name);

        try
        {
            await Task.Delay(100);
            Assert.False(thirdTask.IsCompleted);
        }
        finally
        {
            first.Dispose();
        }

        using var third =
            await thirdTask.WaitAsync(
                TimeSpan.FromSeconds(5));

        Assert.NotNull(third);
    }


    [Fact]
    public async Task SQL129_AbandonedMutex_FailsClosed()
    {
        var name = NewMutexName();
        using var anchor = new Mutex(false, name);

        using var ready = new ManualResetEventSlim(false);

        Exception? ownerFailure = null;

        var ownerThread = new Thread(() =>
        {
            try
            {
                using var mutex = new Mutex(false, name);

                mutex.WaitOne();

                ready.Set();

            }
            catch (Exception exception)
            {
                ownerFailure = exception;
                ready.Set();
            }
        });

        ownerThread.IsBackground = true;
        ownerThread.Start();

        Assert.True(
            ready.Wait(TimeSpan.FromSeconds(5)),
            "Owner thread did not signal readiness.");

        Assert.True(
            ownerThread.Join(TimeSpan.FromSeconds(5)),
            "Owner thread did not terminate.");

        Assert.Null(ownerFailure);

        var exception =
            await Assert.ThrowsAsync<InvalidOperationException>(
                async () =>
                {
                    using var lease =
                        await SqlBackupCrossProcessLock.AcquireAsync(
                            name);
                });

        Assert.Contains(
            "abandoned",
            exception.Message,
            StringComparison.OrdinalIgnoreCase);

        using var recovered =
            await SqlBackupCrossProcessLock.AcquireAsync(name);

        Assert.NotNull(recovered);
    }
}
