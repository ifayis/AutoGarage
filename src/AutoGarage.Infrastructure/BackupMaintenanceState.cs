
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Api.Infrastructure;

public sealed class BackupMaintenanceState
    : IBackupMaintenanceState
{
    private readonly object _sync = new();

    private bool _isActive;
    private int _activeRequests;

    private TaskCompletionSource<bool>? _drained;

    public bool IsActive
    {
        get
        {
            lock (_sync)
                return _isActive;
        }
    }

    public bool TryEnterRequest()
    {
        lock (_sync)
        {
            if (_isActive)
                return false;

            _activeRequests++;
            return true;
        }
    }

    public void ExitRequest()
    {
        lock (_sync)
        {
            if (_activeRequests <= 0)
                throw new InvalidOperationException(
                    "Maintenance request tracking is inconsistent.");

            _activeRequests--;

            if (_isActive && _activeRequests == 0)
                _drained?.TrySetResult(true);
        }
    }

    public async Task BeginAsync(
        CancellationToken cancellationToken = default)
    {
        Task drainTask;

        lock (_sync)
        {
            if (_isActive)
                throw new InvalidOperationException(
                    "Maintenance mode is already active.");

            _isActive = true;

            _drained = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            if (_activeRequests == 0)
                _drained.TrySetResult(true);

            drainTask = _drained.Task;
        }

        await drainTask.WaitAsync(cancellationToken);
    }

    public void End()
    {
        lock (_sync)
        {
            if (!_isActive)
                throw new InvalidOperationException(
                    "Maintenance mode is not active.");

            _isActive = false;
            _drained = null;
        }
    }
}
