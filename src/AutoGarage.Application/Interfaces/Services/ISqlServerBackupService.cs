namespace AutoGarage.Application.Interfaces.Services;

public interface ISqlServerBackupService
{
    Task CreateFullBackupAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default);

    Task VerifyAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default);

    Task<Guid> VerifyAndGetBackupSetGuidAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default);

    Task RestoreAsync(
        string serverBackupPath,
        CancellationToken cancellationToken = default);
}