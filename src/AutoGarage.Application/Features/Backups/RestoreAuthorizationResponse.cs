namespace AutoGarage.Application.Features.Backups;

public sealed class RestoreAuthorizationResponse
{
    public Guid AuthorizationId { get; init; }

    public Guid BackupHistoryId { get; init; }

    public string TargetDatabase { get; init; } = string.Empty;

    public DateTimeOffset ExpiresAtUtc { get; init; }

    public string Message { get; init; } = string.Empty;
}