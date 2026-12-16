namespace AutoGarage.Infrastructure.Backups.Options;

public sealed class SqlServerBackupOptions
{
    public const string SectionName = "SqlServerBackup";

    public int BackupCommandTimeoutSeconds { get; set; } = 1800;

    public int VerificationCommandTimeoutSeconds { get; set; } = 900;

    public int ConnectionTimeoutSeconds { get; set; } = 30;

    public int TerminationVerificationTimeoutSeconds { get; set; } = 30;

    public int TerminationPollingIntervalMilliseconds { get; set; } = 250;

    public void Validate()
    {
        if (BackupCommandTimeoutSeconds is < 60 or > 86400)
        {
            throw new ArgumentOutOfRangeException(
                nameof(BackupCommandTimeoutSeconds),
                "Backup timeout must be between 60 and 86400 seconds.");
        }

        if (VerificationCommandTimeoutSeconds is < 60 or > 86400)
        {
            throw new ArgumentOutOfRangeException(
                nameof(VerificationCommandTimeoutSeconds),
                "Verification timeout must be between 60 and 86400 seconds.");
        }

        if (ConnectionTimeoutSeconds is < 5 or > 120)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ConnectionTimeoutSeconds),
                "Connection timeout must be between 5 and 120 seconds.");
        }

        if (TerminationVerificationTimeoutSeconds is < 5 or > 300)
        {
            throw new ArgumentOutOfRangeException(
                nameof(TerminationVerificationTimeoutSeconds),
                "Termination verification timeout must be " +
                "between 5 and 300 seconds.");
        }

        if (TerminationPollingIntervalMilliseconds is < 100 or > 5000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(TerminationPollingIntervalMilliseconds),
                "Termination polling interval must be " +
                "between 100 and 5000 milliseconds.");
        }

        if (TerminationPollingIntervalMilliseconds >=
            TerminationVerificationTimeoutSeconds * 1000)
        {
            throw new ArgumentException(
                "Termination polling interval must be shorter " +
                "than the verification timeout.",
                nameof(TerminationPollingIntervalMilliseconds));
        }
    }
}