using Microsoft.Data.SqlClient;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal interface ISqlBackupCommandExecutor
{
    Task ExecuteAsync(
        SqlCommand command,
        CancellationToken cancellationToken = default);
}