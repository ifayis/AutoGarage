namespace AutoGarage.Application.Features.Backups;

public sealed class BackupProtectionConflictException
    : InvalidOperationException
{
    public BackupProtectionConflictException(
        string message)
        : base(message)
    {
    }
}