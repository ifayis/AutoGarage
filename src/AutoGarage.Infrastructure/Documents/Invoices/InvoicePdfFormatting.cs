using System.Globalization;

namespace AutoGarage.Infrastructure.Documents.Invoices;

internal static class InvoicePdfFormatting
{
    private static readonly CultureInfo Culture =
        CultureInfo.InvariantCulture;

    public static string Money(decimal amount)
    {
        return amount.ToString("N3", Culture);
    }

    public static string Quantity(long quantity)
    {
        return quantity.ToString("0", Culture);
    }

    public static string Percentage(decimal rate)
    {
        return rate.ToString("0.####", Culture) + "%";
    }

    public static string Date(DateTime date)
    {
        return date.ToString("dd/MM/yyyy", Culture);
    }

    public static string OmanDateTime(DateTime utcDate)
    {
        var utc = DateTime.SpecifyKind(
            utcDate,
            DateTimeKind.Utc);

        return utc.AddHours(4)
            .ToString("dd/MM/yyyy HH:mm", Culture);
    }

    public static string? JoinNonEmpty(
        string separator,
        params string?[] values)
    {
        var parts = values
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .ToArray();

        return parts.Length == 0
            ? null
            : string.Join(separator, parts);
    }

    public static string SafeFileName(string value)
    {
        var characters = value
            .Select(x =>
                char.IsLetterOrDigit(x) ||
                x == '-' ||
                x == '_'
                    ? x
                    : '_')
            .ToArray();

        var result = new string(characters);

        return string.IsNullOrWhiteSpace(result)
            ? "Invoice"
            : result;
    }
}