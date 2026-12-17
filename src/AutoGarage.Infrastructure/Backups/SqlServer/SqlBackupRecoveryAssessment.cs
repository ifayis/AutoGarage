
namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal enum SqlBackupRecoveryAssessmentStatus
{
    Clean,
    MissingExecutionIdentity,
    TerminationNotConfirmed,
    RequiresAdministratorReview,
    UnexpectedStagingEntry
}

internal sealed record SqlBackupRecoveryAssessment(
    Guid? OperationId,
    SqlBackupRecoveryAssessmentStatus Status,
    string Message)
{
    public bool CanStartNewBackup =>
        Status == SqlBackupRecoveryAssessmentStatus.Clean;

    public bool CanDeletePlaintext => false;
}
