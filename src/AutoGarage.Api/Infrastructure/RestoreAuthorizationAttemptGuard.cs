namespace AutoGarage.Api.Infrastructure;

public sealed class RestoreAuthorizationAttemptGuard
{
    private const int MaximumFailedAttempts = 5;

    private static readonly TimeSpan FailureWindow =
        TimeSpan.FromMinutes(15);

    private static readonly TimeSpan BlockDuration =
        TimeSpan.FromMinutes(15);

    private readonly object _sync = new();

    private readonly Queue<DateTimeOffset> _failures = new();

    private DateTimeOffset? _blockedUntilUtc;

    private bool _verificationInProgress;

    public bool TryBeginVerification(
        out int retryAfterSeconds)
    {
        lock (_sync)
        {
            var now = DateTimeOffset.UtcNow;

            RemoveExpiredFailures(now);

            if (_blockedUntilUtc.HasValue)
            {
                if (_blockedUntilUtc.Value > now)
                {
                    retryAfterSeconds = Math.Max(
                        1,
                        (int)Math.Ceiling(
                            (_blockedUntilUtc.Value - now)
                            .TotalSeconds));

                    return false;
                }

                _blockedUntilUtc = null;
                _failures.Clear();
            }

            if (_verificationInProgress)
            {
                retryAfterSeconds = 2;
                return false;
            }

            _verificationInProgress = true;
            retryAfterSeconds = 0;

            return true;
        }
    }

    public void CompleteVerification(bool successful)
    {
        lock (_sync)
        {
            if (!_verificationInProgress)
            {
                throw new InvalidOperationException(
                    "No restore authorization verification " +
                    "is currently active.");
            }

            _verificationInProgress = false;

            if (successful)
            {
                _failures.Clear();
                _blockedUntilUtc = null;
                return;
            }

            var now = DateTimeOffset.UtcNow;

            RemoveExpiredFailures(now);

            _failures.Enqueue(now);

            if (_failures.Count >= MaximumFailedAttempts)
            {
                _blockedUntilUtc = now.Add(BlockDuration);
            }
        }
    }

    public void CancelVerification()
    {
        lock (_sync)
        {
            _verificationInProgress = false;
        }
    }

    private void RemoveExpiredFailures(
        DateTimeOffset now)
    {
        while (_failures.Count > 0 &&
               now - _failures.Peek() >= FailureWindow)
        {
            _failures.Dequeue();
        }
    }
}