namespace AutoGarage.Infrastructure.Backups.SqlServer;

public sealed class SqlBackupOperationLock
{
    private static readonly SemaphoreSlim OperationGate =
        new(initialCount: 1, maxCount: 1);

    public async Task<IDisposable> AcquireAsync(
        CancellationToken cancellationToken = default)
    {
        await OperationGate.WaitAsync(cancellationToken);

        return new LockHandle(OperationGate);
    }

    private sealed class LockHandle : IDisposable
    {
        private SemaphoreSlim? _gate;

        public LockHandle(SemaphoreSlim gate)
        {
            _gate = gate;
        }

        public void Dispose()
        {
            var gate = Interlocked.Exchange(
                ref _gate,
                null);

            gate?.Release();
        }
    }
}