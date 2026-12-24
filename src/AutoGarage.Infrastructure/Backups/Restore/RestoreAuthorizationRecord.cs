namespace AutoGarage.Infrastructure.Backups.Restore;

internal sealed record RestoreAuthorizationRecord
{
    public int Version { get; init; }

    public Guid AuthorizationId { get; init; }

    public Guid BackupHistoryId { get; init; }

    public long AdministratorId { get; init; }

    public string TargetDatabase { get; init; } = string.Empty;

    public string MachineName { get; init; } = string.Empty;

    public string SqlServerName { get; init; } = string.Empty;

    public string BackupSha256 { get; init; } = string.Empty;

    public DateTimeOffset IssuedAtUtc { get; init; }

    public DateTimeOffset ExpiresAtUtc { get; init; }
}