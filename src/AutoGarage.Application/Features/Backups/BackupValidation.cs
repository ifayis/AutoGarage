namespace AutoGarage.Application.Features.Backups;

public static class BackupValidation
{
    public static void RequireBackupId(Guid id)
    {
        if (id == Guid.Empty) throw new ArgumentException("Backup ID is required.", nameof(id));
    }
}
