
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupSettingsService : IBackupSettingsService
{
    private readonly IBackupSettingsRepository _repository;

    public BackupSettingsService(
        IBackupSettingsRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));
    }

    public Task<BackupSettings?> GetAsync(
        CancellationToken cancellationToken = default)
    {
        return _repository.GetAsync(cancellationToken);
    }

    public Task<BackupSettings> UpdateRetentionAsync(
        UpdateBackupRetentionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.DailyRetentionDays <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.DailyRetentionDays));
        }

        if (request.MonthlyRetentionMonths <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.MonthlyRetentionMonths));
        }

        return _repository.UpdateAsync(
            settings =>
            {
                settings.DailyRetentionDays =
                    request.DailyRetentionDays;

                settings.MonthlyRetentionMonths =
                    request.MonthlyRetentionMonths;
            },
            cancellationToken);
    }
}
