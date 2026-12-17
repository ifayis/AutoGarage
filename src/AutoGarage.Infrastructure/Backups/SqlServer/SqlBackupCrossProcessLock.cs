
namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupCrossProcessLock : IDisposable
{
    internal const string DefaultMutexName =
        @"Global\AutoGarage.SqlBackup.Engine.v1";

    private readonly ManualResetEventSlim _releaseSignal =
        new(false);

    private readonly ManualResetEventSlim _workerCompleted =
        new(false);

    private int _disposed;

    private SqlBackupCrossProcessLock()
    {
    }

    public static Task<SqlBackupCrossProcessLock> AcquireAsync(
        CancellationToken cancellationToken = default)
    {
        return AcquireAsync(
            DefaultMutexName,
            cancellationToken);
    }

    internal static Task<SqlBackupCrossProcessLock> AcquireAsync(
        string mutexName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mutexName);
        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "AutoGarage cross-process SQL backup locking " +
                "currently requires Windows.");
        }

        var lease = new SqlBackupCrossProcessLock();

        var completion =
            new TaskCompletionSource<SqlBackupCrossProcessLock>(
                TaskCreationOptions.RunContinuationsAsynchronously);

        var worker = new Thread(() =>
            lease.RunWorker(
                mutexName,
                cancellationToken,
                completion))
        {
            IsBackground = true,
            Name = "AutoGarage.SqlBackup.MutexOwner"
        };

        try
        {
            worker.Start();
        }
        catch
        {
            lease._releaseSignal.Dispose();
            lease._workerCompleted.Dispose();
            throw;
        }

        return completion.Task;
    }

    private void RunWorker(
        string mutexName,
        CancellationToken cancellationToken,
        TaskCompletionSource<SqlBackupCrossProcessLock> completion)
    {
        Mutex? mutex = null;
        var ownsMutex = false;

        try
        {
            mutex = new Mutex(false, mutexName);

            int index;

            try
            {
                index = WaitHandle.WaitAny(
                    new WaitHandle[]
                    {
                        mutex,
                        cancellationToken.WaitHandle
                    });
            }
            catch (AbandonedMutexException exception)
            {
                ownsMutex = true;

                throw new InvalidOperationException(
                    "An abandoned AutoGarage SQL backup mutex " +
                    "was detected. Native SQL termination and " +
                    "staging recovery must be verified before " +
                    "another backup operation is started.",
                    exception);
            }

            if (index == 1)
            {
                throw new OperationCanceledException(
                    cancellationToken);
            }

            if (index != 0)
            {
                throw new InvalidOperationException(
                    "Unexpected mutex wait result.");
            }

            ownsMutex = true;

            cancellationToken.ThrowIfCancellationRequested();

            completion.TrySetResult(this);

            _releaseSignal.Wait();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
        finally
        {
            if (ownsMutex)
            {
                try
                {
                    mutex!.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
            }

            mutex?.Dispose();

            _workerCompleted.Set();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _releaseSignal.Set();

        _workerCompleted.Wait();

        _releaseSignal.Dispose();
        _workerCompleted.Dispose();
    }
}
