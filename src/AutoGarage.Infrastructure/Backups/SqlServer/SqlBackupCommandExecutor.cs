using Microsoft.Data.SqlClient;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal sealed class SqlBackupCommandExecutor
    : ISqlBackupCommandExecutor
{
    public async Task ExecuteAsync(
        SqlCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        cancellationToken.ThrowIfCancellationRequested();

        await command.ExecuteNonQueryAsync(
            cancellationToken);
    }
}