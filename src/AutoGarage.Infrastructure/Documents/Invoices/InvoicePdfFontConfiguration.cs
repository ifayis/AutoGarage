using QuestPDF.Drawing;

namespace AutoGarage.Infrastructure.Documents.Invoices;

public static class InvoicePdfFontConfiguration
{
    public const string EnglishFont = "Noto Sans";

    public const string ArabicFont = "Noto Sans Arabic";

    private static readonly object SyncRoot = new();

    private static bool _initialized;

    public static void Initialize()
    {
        lock (SyncRoot)
        {
            if (_initialized)
                return;

            QuestPDF.Settings.UseEnvironmentFonts = false;

            QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable =
                true;

            RegisterFont("NotoSans-Regular.ttf");

            RegisterFont("NotoSans-Bold.ttf");

            RegisterFont("NotoSansArabic-Regular.ttf");

            _initialized = true;
        }
    }

    private static void RegisterFont(string fileName)
    {
        var assembly =
            typeof(InvoicePdfFontConfiguration).Assembly;

        var resourceName = assembly
            .GetManifestResourceNames()
            .SingleOrDefault(x =>
                x.EndsWith(
                    "." + fileName,
                    StringComparison.OrdinalIgnoreCase));

        if (resourceName == null)
        {
            throw new InvalidOperationException(
                $"Required invoice font '{fileName}' " +
                "was not found in embedded resources.");
        }

        using var stream =
            assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Unable to load invoice font '{fileName}'.");

        FontManager.RegisterFont(stream);
    }
}