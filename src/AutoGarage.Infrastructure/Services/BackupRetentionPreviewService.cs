
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupRetentionPreviewService
    : IBackupRetentionPreviewService
{
    private readonly IBackupCatalogService _catalog;
    private readonly IBackupSettingsRepository _settings;

    public BackupRetentionPreviewService(
        IBackupCatalogService catalog,
        IBackupSettingsRepository settings)
    {
        _catalog = catalog ??
            throw new ArgumentNullException(nameof(catalog));

        _settings = settings ??
            throw new ArgumentNullException(nameof(settings));
    }

    public async Task<IReadOnlyList<BackupRetentionPreviewItem>>
        GetPreviewAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var settings = await _settings.GetAsync(
            cancellationToken);

        if (settings is null)
        {
            throw new InvalidOperationException(
                "Backup settings are not initialized.");
        }

        if (settings.DailyRetentionDays <= 0 ||
            settings.MonthlyRetentionMonths <= 0)
        {
            throw new InvalidOperationException(
                "Backup retention settings are invalid.");
        }

        var histories = await _catalog.GetAllAsync(
            cancellationToken);

        var now = DateTime.UtcNow;

        var latestVerifiedId = histories
            .Where(IsVerifiedCompletedBackup)
            .OrderByDescending(x => x.BackupCompletedAt)
            .ThenByDescending(x => x.BackupHistoryId)
            .Select(x => (Guid?)x.BackupHistoryId)
            .FirstOrDefault();

        var result = new List<BackupRetentionPreviewItem>();

        foreach (var history in histories)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var item = new BackupRetentionPreviewItem
            {
                BackupHistoryId = history.BackupHistoryId,
                BackupFileName = history.BackupFileName,
                BackupCompletedAt = history.BackupCompletedAt,
                IsMonthlyRecoveryPoint =
                    history.IsMonthlyRecoveryPoint,
                IsProtected = history.IsProtected,
                Decision = "Retain"
            };

            if (!IsVerifiedCompletedBackup(history))
            {
                item.Reason =
                    "Backup is not a verified completed backup.";
            }
            else if (history.BackupHistoryId == latestVerifiedId)
            {
                item.Reason =
                    "Newest verified recovery point is protected.";
            }
            else if (history.IsProtected)
            {
                item.Reason =
                    "Backup is explicitly protected.";
            }
            else if (history.RetainUntilUtc.HasValue &&
                     history.RetainUntilUtc.Value > now)
            {
                item.Reason =
                    "Backup has an active retain-until deadline.";
            }
            else if (history.BackupCompletedAt!.Value > now)
            {
                item.Reason =
                    "Backup completion time is in the future.";
            }
            else if (history.IsMonthlyRecoveryPoint)
            {
                if (HasElapsedCalendarMonths(
                    history.BackupCompletedAt.Value,
                    now,
                    settings.MonthlyRetentionMonths))
                {
                    item.Decision = "PotentialCandidate";
                    item.Reason =
                        "Monthly retention period elapsed; " +
                        "physical and journal checks required.";
                }
                else
                {
                    item.Reason =
                        "Within monthly retention period.";
                }
            }
            else
            {
                var age = now -
                    history.BackupCompletedAt.Value;

                if (age.TotalDays >=
                    settings.DailyRetentionDays)
                {
                    item.Decision = "PotentialCandidate";
                    item.Reason =
                        "Daily retention period elapsed; " +
                        "physical and journal checks required.";
                }
                else
                {
                    item.Reason =
                        "Within daily retention period.";
                }
            }

            result.Add(item);
        }

        return result;
    }

    private static bool IsVerifiedCompletedBackup(
        BackupHistory history)
    {
        return !history.IsDeleted &&
               history.Status ==
                   BackupStatus.Completed.ToString() &&
               history.IsSuccessful &&
               history.IsEncrypted &&
               history.IsVerified &&
               history.IncludesDatabase &&
               history.BackupCompletedAt.HasValue &&
               history.FileSizeBytes > 0 &&
               !string.IsNullOrWhiteSpace(
                   history.Sha256Checksum) &&
               string.IsNullOrEmpty(history.FailureCode);
    }

    private static bool HasElapsedCalendarMonths(
        DateTime completedAt,
        DateTime now,
        int retentionMonths)
    {
        if (completedAt > now)
            return false;

        var months =
            (now.Year - completedAt.Year) * 12 +
            now.Month - completedAt.Month;

        if (months <= 0)
            return false;

        if (completedAt.AddMonths(months) > now)
            months--;

        return months >= retentionMonths;
    }
}
