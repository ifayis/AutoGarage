
using AutoGarage.Application.Features.Backups;

namespace AutoGarage.Application.Interfaces.Services;

public interface IBackupRetentionPreviewService
{
    Task<IReadOnlyList<BackupRetentionPreviewItem>>
        GetPreviewAsync(
            CancellationToken cancellationToken = default);
}
