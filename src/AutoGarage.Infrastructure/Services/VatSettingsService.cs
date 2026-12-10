using AutoGarage.Application.Features.Settings.VAT;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class VatSettingsService
    : IVatSettingsService
{
    private readonly IVatSettingsRepository _repository;

    public VatSettingsService(
        IVatSettingsRepository repository)
    {
        _repository = repository;
    }

    // =====================================================
    // GET CURRENT VAT SETTINGS
    // =====================================================

    public async Task<VatSettingsResponse?> GetCurrentAsync(
        CancellationToken cancellationToken = default)
    {
        return await GetEffectiveAsync(
            GetOmanToday(),
            cancellationToken);
    }

    // =====================================================
    // GET EFFECTIVE VAT SETTINGS
    // =====================================================

    public async Task<VatSettingsResponse?> GetEffectiveAsync(
        DateTime effectiveDate,
        CancellationToken cancellationToken = default)
    {
        if (effectiveDate == default)
        {
            throw new ArgumentException(
                "A valid effective date is required.");
        }

        var settings = await _repository.GetEffectiveAsync(
            effectiveDate.Date,
            cancellationToken);

        return settings is null
            ? null
            : MapResponse(settings, GetOmanToday());
    }

    // =====================================================
    // GET VAT HISTORY
    // =====================================================

    public async Task<IReadOnlyList<VatSettingsResponse>>
        GetHistoryAsync(
            CancellationToken cancellationToken = default)
    {
        var records = await _repository.GetHistoryAsync(
            cancellationToken);

        var today = GetOmanToday();

        return records
            .Select(x => MapResponse(x, today))
            .ToList();
    }

    // =====================================================
    // CREATE VAT CONFIGURATION
    // =====================================================

    public async Task<VatSettingsResponse> CreateAsync(
        CreateVatSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!request.VatRate.HasValue)
        {
            throw new ArgumentException(
                "VAT rate is required.");
        }

        if (!request.IsEnabled.HasValue)
        {
            throw new ArgumentException(
                "VAT status is required.");
        }

        if (!request.EffectiveFrom.HasValue ||
            request.EffectiveFrom.Value == DateOnly.MinValue ||
            request.EffectiveFrom.Value == DateOnly.MaxValue)
        {
            throw new ArgumentException(
                "A valid effective date is required.");
        }

        var vatRate = request.VatRate.Value;

        if (vatRate < 0m || vatRate > 100m)
        {
            throw new ArgumentException(
                "VAT rate must be between 0 and 100.");
        }

        if (vatRate != Math.Round(vatRate, 2))
        {
            throw new ArgumentException(
                "VAT rate supports a maximum " +
                "of two decimal places.");
        }

        var effectiveFrom =
            request.EffectiveFrom.Value.ToDateTime(
                TimeOnly.MinValue);

        var settings = new VatSettings
        {
            VatRate = vatRate,

            IsEnabled = request.IsEnabled.Value,

            EffectiveFrom = effectiveFrom,

            EffectiveTo = null
        };

        var saved = await _repository.CreateAsync(
            settings,
            cancellationToken);

        return MapResponse(saved, GetOmanToday());
    }

    // =====================================================
    // GET EFFECTIVE VAT RATE FOR TRANSACTIONS
    // =====================================================

    public async Task<decimal> GetEffectiveVatRateAsync(
        DateTime effectiveDate,
        CancellationToken cancellationToken = default)
    {
        if (effectiveDate == default)
        {
            throw new ArgumentException(
                "A valid transaction date is required.");
        }

        var settings = await _repository.GetEffectiveAsync(
            effectiveDate.Date,
            cancellationToken);

        if (settings == null)
        {
            throw new ArgumentException(
                "No VAT configuration exists for the " +
                "transaction date. Configure VAT settings " +
                "before creating the transaction.");
        }

        if (settings.VatRate < 0m ||
            settings.VatRate > 100m ||
            settings.VatRate !=
                Math.Round(settings.VatRate, 2))
        {
            throw new InvalidOperationException(
                "The configured VAT rate is invalid.");
        }

        return settings.IsEnabled
            ? settings.VatRate
            : 0m;
    }

    // =====================================================
    // RESPONSE MAPPING
    // =====================================================

    private static VatSettingsResponse MapResponse(
        VatSettings settings,
        DateTime today)
    {
        var isScheduled =
            settings.EffectiveFrom.Date > today;

        var isExpired =
            settings.EffectiveTo.HasValue &&
            settings.EffectiveTo.Value.Date < today;

        var isCurrent =
            !isScheduled && !isExpired;

        return new VatSettingsResponse
        {
            VatSettingsId =
                settings.VatSettingsId,

            VatRate =
                settings.VatRate,

            IsEnabled =
                settings.IsEnabled,

            EffectiveFrom =
                settings.EffectiveFrom,

            EffectiveTo =
                settings.EffectiveTo,

            IsCurrent =
                isCurrent,

            IsScheduled =
                isScheduled,

            IsExpired =
                isExpired,

            Status = isScheduled
                ? "Scheduled"
                : isExpired
                    ? "Expired"
                    : "Current",

            CurrencyCode = "OMR"
        };
    }

    private static DateTime GetOmanToday()
    {
        return DateTimeOffset.UtcNow
            .ToOffset(TimeSpan.FromHours(4))
            .Date;
    }
}