using Microsoft.Data.SqlClient;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal interface ISqlBackupTerminationGuard
{
    Task<SqlBackupExecutionIdentity> CaptureAsync(
        SqlConnection executionConnection,
        CancellationToken cancellationToken = default);

    Task<SqlBackupTerminationResult> ConfirmTerminationAsync(
        SqlBackupExecutionIdentity identity);
}