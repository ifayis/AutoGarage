namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed record SqlBackupExecutionIdentity(
    int SessionId,
    Guid ConnectionId,
    DateTime SessionLoginTime,
    string ServerName,
    DateTime ServerStartTime);