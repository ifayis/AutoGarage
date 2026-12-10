namespace AutoGarage.Domain.Constants;

public static class SystemSettingKeys
{
    // Editable system settings
    public const string DateFormat = "DateFormat";

    public const string TimeFormat = "TimeFormat";

    public const string DefaultPageSize = "DefaultPageSize";

    public const string DefaultPaymentMethod =
        "DefaultPaymentMethod";

    public const string EnableLowStockAlerts =
        "EnableLowStockAlerts";

    public const string EnableOutOfStockAlerts =
        "EnableOutOfStockAlerts";

    // Default values
    public const string DefaultDateFormat = "dd/MM/yyyy";

    public const string DefaultTimeFormat = "12-hour";

    public const int DefaultPageSizeValue = 20;

    public const bool DefaultLowStockAlerts = true;

    public const bool DefaultOutOfStockAlerts = true;

    // Fixed business configurations
    public const string CurrencyCode = "OMR";

    public const string CurrencyName = "Omani Rial";

    public const int CurrencyDecimalPlaces = 3;

    public const string TimeZone = "Asia/Muscat";

    public const string InventoryCostingMethod = "FIFO";

    public static IReadOnlyList<string> EditableKeys { get; } =
        Array.AsReadOnly(new[]
        {
            DateFormat,
            TimeFormat,
            DefaultPageSize,
            DefaultPaymentMethod,
            EnableLowStockAlerts,
            EnableOutOfStockAlerts
        });
}