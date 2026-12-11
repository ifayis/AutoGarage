using AutoGarage.Application.Features.Settings.Invoice;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class InvoiceSettingsService
    : IInvoiceSettingsService
{
    private readonly IInvoiceSettingsRepository _repository;

    private readonly INumberSequenceRepository
        _numberSequenceRepository;

    private static readonly string[] SupportedPaperSizes =
    {
        "A4",
        "A5",
        "80mm",
        "58mm"
    };

    public InvoiceSettingsService(
        IInvoiceSettingsRepository repository,
        INumberSequenceRepository numberSequenceRepository)
    {
        _repository = repository;
        _numberSequenceRepository = numberSequenceRepository;
    }

    public async Task<InvoiceSettingsResponse> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var settings = await _repository.GetAsync(
            cancellationToken);

        settings ??= new InvoiceSettings();

        var invoicePrefix = await GetInvoicePrefixAsync(
            cancellationToken);

        return MapResponse(settings, invoicePrefix);
    }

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

                entity.ShowBankDetails =
                    request.ShowBankDetails;

                entity.ShowAmountInWords =
                    request.ShowAmountInWords;

                entity.ShowCustomerBalance =
                    request.ShowCustomerBalance;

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

        var invoicePrefix = await GetInvoicePrefixAsync(
            cancellationToken);

        return MapResponse(settings, invoicePrefix);
    }

    private async Task<string> GetInvoicePrefixAsync(
        CancellationToken cancellationToken)
    {
        var sequences =
            await _numberSequenceRepository.GetAllAsync(
                cancellationToken);

        var salesSequence = sequences.SingleOrDefault(x =>
            string.Equals(
                x.SequenceName,
                NumberSequenceNames.SalesInvoice,
                StringComparison.OrdinalIgnoreCase));

        return salesSequence?.Prefix
            ?? NumberSequenceNames.DefaultSalesPrefix;
    }

    private static InvoiceSettingsResponse MapResponse(
        InvoiceSettings settings,
        string invoicePrefix)
    {
        return new InvoiceSettingsResponse
        {
            InvoiceSettingsId =
                settings.InvoiceSettingsId,

            InvoiceTitle =
                settings.InvoiceTitle,

            InvoicePrefix =
                invoicePrefix,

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

            ShowBankDetails =
                settings.ShowBankDetails,

            ShowAmountInWords =
                settings.ShowAmountInWords,

            ShowCustomerBalance =
                settings.ShowCustomerBalance,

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