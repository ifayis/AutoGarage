using AutoGarage.Application.Features.Settings.Invoice;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class InvoiceSettingsService
    : IInvoiceSettingsService
{
    private readonly IInvoiceSettingsRepository _repository;

    private static readonly string[] SupportedPaperSizes =
    {
        "A4",
        "A5",
        "80mm",
        "58mm"
    };

    public InvoiceSettingsService(
        IInvoiceSettingsRepository repository)
    {
        _repository = repository;
    }

    // =====================================================
    // GET INVOICE SETTINGS
    // =====================================================

    public async Task<InvoiceSettingsResponse> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var settings = await _repository.GetAsync(
            cancellationToken);

        if (settings == null)
        {
            settings = new InvoiceSettings();
        }

        return MapResponse(settings);
    }

    // =====================================================
    // UPDATE INVOICE SETTINGS
    // =====================================================

    public async Task<InvoiceSettingsResponse> UpdateAsync(
        UpdateInvoiceSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var invoiceTitle = NormalizeRequired(
            request.InvoiceTitle,
            "Invoice title",
            100);

        var paperSize = NormalizePaperSize(
            request.PaperSize);

        var termsAndConditions = NormalizeOptional(
            request.TermsAndConditions,
            "Terms and conditions",
            2000,
            allowMultiline: true);

        var footerText = NormalizeOptional(
            request.FooterText,
            "Footer text",
            500,
            allowMultiline: true);

        if (request.PrintCopies < 1 ||
            request.PrintCopies > 5)
        {
            throw new ArgumentException(
                "Print copies must be between 1 and 5.");
        }

        // Until tax invoice rules are integrated,
        // prevent disabling VAT information.

        if (!request.ShowVAT)
        {
            throw new ArgumentException(
                "VAT display cannot be disabled.");
        }

        if (!request.ShowVATIN)
        {
            throw new ArgumentException(
                "VATIN display cannot be disabled.");
        }

        var settings = await _repository.UpdateAsync(
            entity =>
            {
                entity.InvoiceTitle = invoiceTitle;

                entity.PaperSize = paperSize;

                entity.ShowCompanyLogo =
                    request.ShowCompanyLogo;

                entity.ShowVAT =
                    request.ShowVAT;

                entity.ShowCustomerDetails =
                    request.ShowCustomerDetails;

                entity.ShowPaymentDetails =
                    request.ShowPaymentDetails;

                entity.ShowStoreLocation =
                    request.ShowStoreLocation;

                entity.ShowCRNumber =
                    request.ShowCRNumber;

                entity.ShowVATIN =
                    request.ShowVATIN;

                entity.ShowProductCode =
                    request.ShowProductCode;

                entity.ShowBarcode =
                    request.ShowBarcode;

                entity.ShowCashierName =
                    request.ShowCashierName;

                entity.PrintCopies =
                    request.PrintCopies;

                entity.AutoOpenPrintDialog =
                    request.AutoOpenPrintDialog;

                entity.TermsAndConditions =
                    termsAndConditions;

                entity.FooterText =
                    footerText;
            },
            cancellationToken);

        return MapResponse(settings);
    }

    // =====================================================
    // RESPONSE MAPPING
    // =====================================================

    private static InvoiceSettingsResponse MapResponse(
        InvoiceSettings settings)
    {
        return new InvoiceSettingsResponse
        {
            InvoiceSettingsId =
                settings.InvoiceSettingsId,

            InvoiceTitle =
                settings.InvoiceTitle,

            InvoicePrefix =
                settings.InvoicePrefix,

            PaperSize =
                settings.PaperSize,

            ShowCompanyLogo =
                settings.ShowCompanyLogo,

            ShowVAT =
                settings.ShowVAT,

            ShowCustomerDetails =
                settings.ShowCustomerDetails,

            ShowPaymentDetails =
                settings.ShowPaymentDetails,

            ShowStoreLocation =
                settings.ShowStoreLocation,

            ShowCRNumber =
                settings.ShowCRNumber,

            ShowVATIN =
                settings.ShowVATIN,

            ShowProductCode =
                settings.ShowProductCode,

            ShowBarcode =
                settings.ShowBarcode,

            ShowCashierName =
                settings.ShowCashierName,

            PrintCopies =
                settings.PrintCopies,

            AutoOpenPrintDialog =
                settings.AutoOpenPrintDialog,

            TermsAndConditions =
                settings.TermsAndConditions,

            FooterText =
                settings.FooterText,

            CurrencyCode = "OMR",

            CurrencyDecimalPlaces = 3,

            CreatedAt =
                settings.CreatedAt,

            UpdatedAt =
                settings.UpdatedAt
        };
    }

    // =====================================================
    // VALIDATION HELPERS
    // =====================================================

    private static string NormalizePaperSize(
        string? paperSize)
    {
        if (string.IsNullOrWhiteSpace(paperSize))
        {
            throw new ArgumentException(
                "Paper size is required.");
        }

        var normalized = paperSize
            .Trim()
            .Replace(" ", string.Empty);

        var supportedSize =
            SupportedPaperSizes.FirstOrDefault(
                size => string.Equals(
                    size,
                    normalized,
                    StringComparison.OrdinalIgnoreCase));

        if (supportedSize == null)
        {
            throw new ArgumentException(
                "Invalid paper size. Supported sizes are " +
                "A4, A5, 80mm and 58mm.");
        }

        return supportedSize;
    }

    private static string NormalizeRequired(
        string? value,
        string fieldName,
        int maxLength)
    {
        var normalized = NormalizeOptional(
            value,
            fieldName,
            maxLength);

        if (normalized == null)
        {
            throw new ArgumentException(
                $"{fieldName} is required.");
        }

        return normalized;
    }

    private static string? NormalizeOptional(
        string? value,
        string fieldName,
        int maxLength,
        bool allowMultiline = false)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var normalized = value.Trim();

        if (normalized.Length > maxLength)
        {
            throw new ArgumentException(
                $"{fieldName} must not exceed " +
                $"{maxLength} characters.");
        }

        foreach (var character in normalized)
        {
            if (!char.IsControl(character))
                continue;

            if (allowMultiline &&
                (character == '\r' ||
                 character == '\n' ||
                 character == '\t'))
            {
                continue;
            }

            throw new ArgumentException(
                $"{fieldName} contains invalid characters.");
        }

        return normalized;
    }
}