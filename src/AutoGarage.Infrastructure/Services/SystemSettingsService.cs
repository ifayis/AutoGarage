using System.Globalization;
using AutoGarage.Application.Features.Settings.System;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class SystemSettingsService
    : ISystemSettingsService
{
    private readonly ISystemSettingsRepository _repository;

    private static readonly string[] AllowedDateFormats =
    {
        "dd/MM/yyyy",
        "MM/dd/yyyy",
        "yyyy-MM-dd"
    };

    private static readonly string[] AllowedTimeFormats =
    {
        "12-hour",
        "24-hour"
    };

    private static readonly int[] AllowedPageSizes =
    {
        10,
        20,
        25,
        50,
        100
    };

    public SystemSettingsService(
        ISystemSettingsRepository repository)
    {
        _repository = repository;
    }

    // =====================================================
    // GET SYSTEM SETTINGS
    // =====================================================

    public async Task<SystemSettingsResponse> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var records = await _repository.GetAllAsync(
            cancellationToken);

        return MapResponse(records);
    }

    // =====================================================
    // UPDATE SYSTEM SETTINGS
    // =====================================================

    public async Task<SystemSettingsResponse> UpdateAsync(
        UpdateSystemSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dateFormat = request.DateFormat?.Trim();

        if (string.IsNullOrWhiteSpace(dateFormat) ||
            !AllowedDateFormats.Contains(
                dateFormat,
                StringComparer.Ordinal))
        {
            throw new ArgumentException(
                "Date format must be dd/MM/yyyy, " +
                "MM/dd/yyyy or yyyy-MM-dd.");
        }

        var timeFormat = request.TimeFormat?
            .Trim()
            .ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(timeFormat) ||
            !AllowedTimeFormats.Contains(timeFormat))
        {
            throw new ArgumentException(
                "Time format must be 12-hour or 24-hour.");
        }

        if (!request.DefaultPageSize.HasValue ||
            !AllowedPageSizes.Contains(
                request.DefaultPageSize.Value))
        {
            throw new ArgumentException(
                "Default page size must be " +
                "10, 20, 25, 50 or 100.");
        }

        var paymentMethod =
            PaymentMethods.Normalize(
                request.DefaultPaymentMethod);

        if (paymentMethod is null)
        {
            throw new ArgumentException(
                "Default payment method must be Cash, " +
                "Card, Bank Transfer or Other.");
        }

        if (!request.EnableLowStockAlerts.HasValue)
        {
            throw new ArgumentException(
                "Low stock alert preference is required.");
        }

        if (!request.EnableOutOfStockAlerts.HasValue)
        {
            throw new ArgumentException(
                "Out-of-stock alert preference is required.");
        }

        var values = new Dictionary<string, string>
        {
            [SystemSettingKeys.DateFormat] =
                dateFormat,

            [SystemSettingKeys.TimeFormat] =
                timeFormat,

            [SystemSettingKeys.DefaultPageSize] =
                request.DefaultPageSize.Value.ToString(
                    CultureInfo.InvariantCulture),

            [SystemSettingKeys.DefaultPaymentMethod] =
                paymentMethod,

            [SystemSettingKeys.EnableLowStockAlerts] =
                request.EnableLowStockAlerts.Value
                    ? "true"
                    : "false",

            [SystemSettingKeys.EnableOutOfStockAlerts] =
                request.EnableOutOfStockAlerts.Value
                    ? "true"
                    : "false"
        };

        var records = await _repository.UpdateAsync(
            values,
            cancellationToken);

        return MapResponse(records);
    }

    // =====================================================
    // RESPONSE MAPPING
    // =====================================================

    private static SystemSettingsResponse MapResponse(
        IReadOnlyList<SystemSetting> records)
    {
        if (records.GroupBy(
                x => x.SettingKey,
                StringComparer.OrdinalIgnoreCase)
            .Any(x => x.Count() > 1))
        {
            throw new InvalidOperationException(
                "Duplicate system settings exist.");
        }

        var settings = records.ToDictionary(
            x => x.SettingKey,
            x => x.SettingValue,
            StringComparer.OrdinalIgnoreCase);

        var dateFormat = GetValue(
            settings,
            SystemSettingKeys.DateFormat,
            SystemSettingKeys.DefaultDateFormat);

        if (!AllowedDateFormats.Contains(
            dateFormat,
            StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                "The stored date format is invalid.");
        }

        var timeFormat = GetValue(
            settings,
            SystemSettingKeys.TimeFormat,
            SystemSettingKeys.DefaultTimeFormat);

        if (!AllowedTimeFormats.Contains(timeFormat))
        {
            throw new InvalidOperationException(
                "The stored time format is invalid.");
        }

        var pageSizeValue = GetValue(
            settings,
            SystemSettingKeys.DefaultPageSize,
            SystemSettingKeys.DefaultPageSizeValue.ToString(
                CultureInfo.InvariantCulture));

        if (!int.TryParse(
                pageSizeValue,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var pageSize) ||
            !AllowedPageSizes.Contains(pageSize))
        {
            throw new InvalidOperationException(
                "The stored default page size is invalid.");
        }

        var paymentMethod = PaymentMethods.Normalize(
            GetValue(
                settings,
                SystemSettingKeys.DefaultPaymentMethod,
                PaymentMethods.Cash));

        if (paymentMethod is null)
        {
            throw new InvalidOperationException(
                "The stored default payment method is invalid.");
        }

        return new SystemSettingsResponse
        {
            CurrencyCode =
                SystemSettingKeys.CurrencyCode,

            CurrencyName =
                SystemSettingKeys.CurrencyName,

            CurrencyDecimalPlaces =
                SystemSettingKeys.CurrencyDecimalPlaces,

            TimeZone =
                SystemSettingKeys.TimeZone,

            InventoryCostingMethod =
                SystemSettingKeys.InventoryCostingMethod,

            DateFormat =
                dateFormat,

            TimeFormat =
                timeFormat,

            DefaultPageSize =
                pageSize,

            DefaultPaymentMethod =
                paymentMethod,

            EnableLowStockAlerts =
                GetBoolean(
                    settings,
                    SystemSettingKeys.EnableLowStockAlerts,
                    SystemSettingKeys.DefaultLowStockAlerts),

            EnableOutOfStockAlerts =
                GetBoolean(
                    settings,
                    SystemSettingKeys.EnableOutOfStockAlerts,
                    SystemSettingKeys.DefaultOutOfStockAlerts),

            UpdatedAt = records.Count == 0
                ? null
                : DateTime.SpecifyKind(
                    records.Max(x => x.UpdatedAt),
                    DateTimeKind.Utc)
        };
    }

    // =====================================================
    // HELPERS
    // =====================================================

    private static string GetValue(
        IReadOnlyDictionary<string, string?> settings,
        string key,
        string defaultValue)
    {
        if (!settings.TryGetValue(
            key,
            out var value))
        {
            return defaultValue;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"The stored value for '{key}' is invalid.");
        }

        return value;
    }

    private static bool GetBoolean(
        IReadOnlyDictionary<string, string?> settings,
        string key,
        bool defaultValue)
    {
        var value = GetValue(
            settings,
            key,
            defaultValue ? "true" : "false");

        if (!bool.TryParse(value, out var result))
        {
            throw new InvalidOperationException(
                $"The stored value for '{key}' is invalid.");
        }

        return result;
    }
}