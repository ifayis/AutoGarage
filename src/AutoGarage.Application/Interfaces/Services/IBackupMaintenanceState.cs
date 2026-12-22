
namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupMaintenanceState
{
    bool IsActive { get; }

    bool TryEnterRequest();

    void ExitRequest();

    Task BeginAsync(
        CancellationToken cancellationToken = default);

    void End();
}
