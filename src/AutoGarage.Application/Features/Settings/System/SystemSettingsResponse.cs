using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Settings.System;

public sealed class SystemSettingsResponse
{
    // Fixed business configurations

    public string CurrencyCode { get; set; } =
        SystemSettingKeys.CurrencyCode;

    public string CurrencyName { get; set; } =
        SystemSettingKeys.CurrencyName;

    public int CurrencyDecimalPlaces { get; set; } =
        SystemSettingKeys.CurrencyDecimalPlaces;

    public string TimeZone { get; set; } =
        SystemSettingKeys.TimeZone;

    public string InventoryCostingMethod { get; set; } =
        SystemSettingKeys.InventoryCostingMethod;

    public string DateFormat { get; set; } =
        SystemSettingKeys.DefaultDateFormat;

    public string TimeFormat { get; set; } =
        SystemSettingKeys.DefaultTimeFormat;

    public int DefaultPageSize { get; set; } =
        SystemSettingKeys.DefaultPageSizeValue;

    public string DefaultPaymentMethod { get; set; } =
        PaymentMethods.Cash;

    public bool EnableLowStockAlerts { get; set; } =
        SystemSettingKeys.DefaultLowStockAlerts;

    public bool EnableOutOfStockAlerts { get; set; } =
        SystemSettingKeys.DefaultOutOfStockAlerts;

    public DateTime? UpdatedAt { get; set; }
}