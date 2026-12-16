namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal enum SqlBackupTerminationStatus
{
    Confirmed = 1,

    TimedOut = 2,

    MonitoringFailed = 3,

    ServerIdentityChanged = 4
}

internal sealed record SqlBackupTerminationResult(
    SqlBackupTerminationStatus Status,
    string Message,
    Exception? Error = null)
{
    public bool IsConfirmed =>
        Status == SqlBackupTerminationStatus.Confirmed;
}