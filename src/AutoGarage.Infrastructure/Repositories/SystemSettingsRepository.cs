using System.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class SystemSettingsRepository
    : ISystemSettingsRepository
{
    private readonly AutoGarageDbContext _context;

    private static readonly IReadOnlyDictionary<string, string>
        Descriptions = new Dictionary<string, string>
        {
            [SystemSettingKeys.DateFormat] =
                "Preferred date display format.",

            [SystemSettingKeys.TimeFormat] =
                "Preferred time display format.",

            [SystemSettingKeys.DefaultPageSize] =
                "Default number of records per page.",

            [SystemSettingKeys.DefaultPaymentMethod] =
                "Preferred default payment method.",

            [SystemSettingKeys.EnableLowStockAlerts] =
                "Enable low stock notifications.",

            [SystemSettingKeys.EnableOutOfStockAlerts] =
                "Enable out-of-stock notifications."
        };

    public SystemSettingsRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    // =====================================================
    // GET SYSTEM SETTINGS
    // =====================================================

    public async Task<IReadOnlyList<SystemSetting>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var keys = SystemSettingKeys.EditableKeys.ToArray();

        return await _context.SystemSettings
            .AsNoTracking()
            .Where(x => keys.Contains(x.SettingKey))
            .OrderBy(x => x.SettingKey)
            .ToListAsync(cancellationToken);
    }

    // =====================================================
    // UPDATE SYSTEM SETTINGS
    // =====================================================

    public async Task<IReadOnlyList<SystemSetting>> UpdateAsync(
        IReadOnlyDictionary<string, string> values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);

        if (values.Count == 0)
        {
            throw new ArgumentException(
                "At least one system setting is required.");
        }

        foreach (var pair in values)
        {
            if (!SystemSettingKeys.EditableKeys.Contains(
                    pair.Key,
                    StringComparer.Ordinal))
            {
                throw new ArgumentException(
                    $"Setting '{pair.Key}' cannot be modified.");
            }

            if (string.IsNullOrWhiteSpace(pair.Value) ||
                pair.Value.Length > 500)
            {
                throw new ArgumentException(
                    $"Invalid value for setting '{pair.Key}'.");
            }
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var keys =
                SystemSettingKeys.EditableKeys.ToArray();

            var records = await _context.SystemSettings
                .FromSqlRaw(@"
                    SELECT *
                    FROM dbo.SystemSettings
                    WITH (UPDLOCK, HOLDLOCK)")
                .Where(x => keys.Contains(x.SettingKey))
                .AsTracking()
                .ToListAsync(cancellationToken);

            var duplicateKeys = records
                .GroupBy(
                    x => x.SettingKey,
                    StringComparer.OrdinalIgnoreCase)
                .Any(x => x.Count() > 1);

            if (duplicateKeys)
            {
                throw new InvalidOperationException(
                    "Duplicate system settings exist. " +
                    "Database correction is required.");
            }

            var existing = records.ToDictionary(
                x => x.SettingKey,
                StringComparer.OrdinalIgnoreCase);

            var now = DateTime.UtcNow;

            foreach (var pair in values.OrderBy(
                x => x.Key,
                StringComparer.Ordinal))
            {
                if (existing.TryGetValue(
                    pair.Key,
                    out var setting))
                {
                    var description = Descriptions[pair.Key];

                    if (setting.SettingKey != pair.Key ||
                        setting.SettingValue != pair.Value ||
                        setting.Description != description)
                    {
                        setting.SettingKey = pair.Key;

                        setting.SettingValue = pair.Value;

                        setting.Description = description;

                        setting.UpdatedAt = now;
                    }
                }
                else
                {
                    setting = new SystemSetting
                    {
                        SystemSettingId = Guid.NewGuid(),

                        SettingKey = pair.Key,

                        SettingValue = pair.Value,

                        Description = Descriptions[pair.Key],

                        CreatedAt = now,

                        UpdatedAt = now
                    };

                    _context.SystemSettings.Add(setting);

                    existing.Add(
                        pair.Key,
                        setting);
                }
            }

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = existing.Values
                .OrderBy(x => x.SettingKey)
                .ToList();

            await transaction.CommitAsync(
                cancellationToken);

            return result;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }
}