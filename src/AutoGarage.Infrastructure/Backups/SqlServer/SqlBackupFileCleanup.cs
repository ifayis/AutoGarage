namespace AutoGarage.Infrastructure.Backups.SqlServer;

public sealed class SqlBackupFileCleanup
{
    private const int MaximumAttempts = 6;

    private readonly SqlBackupPathValidator _pathValidator;

    public SqlBackupFileCleanup(
        SqlBackupPathValidator pathValidator)
    {
        ArgumentNullException.ThrowIfNull(pathValidator);

        _pathValidator = pathValidator;
    }

    public async Task DeleteAsync(string serverBackupPath)
    {
        for (var attempt = 1;
             attempt <= MaximumAttempts;
             attempt++)
        {
            var path = _pathValidator.ValidateForCleanup(
                serverBackupPath);

            try
            {
                // Require exclusive access before deleting.
                // DeleteOnClose avoids a separate close/delete gap.

                using (var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    bufferSize: 4096,
                    FileOptions.DeleteOnClose))
                {
                }

                return;
            }
            catch (FileNotFoundException)
            {
                return;
            }
            catch (IOException exception)
                when (IsSharingViolation(exception) &&
                      attempt < MaximumAttempts)
            {
                await Task.Delay(
                    TimeSpan.FromMilliseconds(
                        250 * attempt));
            }
        }

        throw new IOException(
            "Unable to remove the temporary SQL backup file.");
    }

    private static bool IsSharingViolation(
        IOException exception)
    {
        var errorCode = exception.HResult & 0xFFFF;

        return errorCode is 32 or 33;
    }
}