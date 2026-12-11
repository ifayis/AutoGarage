namespace AutoGarage.Application.Features.Invoices;

public static class InvoicePaperSizes
{
    public const string A4 = "A4";

    public const string A5 = "A5";

    public const string Thermal80 = "80mm";

    public const string Thermal58 = "58mm";

    public static string Normalize(string? paperSize)
    {
        if (string.IsNullOrWhiteSpace(paperSize))
        {
            throw new ArgumentException(
                "Paper size is required.");
        }

        return paperSize
            .Trim()
            .Replace(" ", string.Empty)
            .ToUpperInvariant() switch
        {
            "A4" => A4,

            "A5" => A5,

            "80MM" => Thermal80,

            "58MM" => Thermal58,

            _ => throw new ArgumentException(
                "Supported paper sizes are " +
                "A4, A5, 80mm and 58mm.")
        };
    }

    public static bool IsInvoiceSize(string paperSize)
    {
        return paperSize is A4 or A5;
    }

    public static bool IsThermalSize(string paperSize)
    {
        return paperSize is Thermal80 or Thermal58;
    }
}