using System.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class VatSettingsRepository
    : IVatSettingsRepository
{
    private readonly AutoGarageDbContext _context;

    public VatSettingsRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    // =====================================================
    // GET EFFECTIVE VAT CONFIGURATION
    // =====================================================

    public async Task<VatSettings?> GetEffectiveAsync(
        DateTime effectiveDate,
        CancellationToken cancellationToken = default)
    {
        var date = effectiveDate.Date;

        var records = await _context
            .Set<VatSettings>()
            .AsNoTracking()
            .Where(x =>
                x.EffectiveFrom <= date &&
                (!x.EffectiveTo.HasValue ||
                 x.EffectiveTo.Value >= date))
            .Take(2)
            .ToListAsync(cancellationToken);

        if (records.Count > 1)
        {
            throw new InvalidOperationException(
                "Overlapping VAT configurations exist. " +
                "Database correction is required.");
        }

        return records.SingleOrDefault();
    }

    // =====================================================
    // GET VAT HISTORY
    // =====================================================

    public async Task<IReadOnlyList<VatSettings>>
        GetHistoryAsync(
            CancellationToken cancellationToken = default)
    {
        return await _context
            .Set<VatSettings>()
            .AsNoTracking()
            .OrderByDescending(x => x.EffectiveFrom)
            .ThenByDescending(x => x.VatSettingsId)
            .ToListAsync(cancellationToken);
    }

    // =====================================================
    // CREATE VAT CONFIGURATION
    // =====================================================

    public async Task<VatSettings> CreateAsync(
        VatSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.VatRate < 0m ||
            settings.VatRate > 100m ||
            settings.VatRate !=
        Math.Round(settings.VatRate, 2))
        {
            throw new ArgumentException(
                "VAT rate must be between 0 and 100 " +
                "with a maximum of two decimal places.");
        }

        if (settings.EffectiveFrom == default ||
            settings.EffectiveFrom.Date == DateTime.MaxValue.Date)
        {
            throw new ArgumentException(
                "A valid VAT effective date is required.");
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var records = await _context
                .Set<VatSettings>()
                .FromSqlRaw(@"
                    SELECT *
                    FROM dbo.VatSettings
                    WITH (UPDLOCK, HOLDLOCK)")
                .AsTracking()
                .ToListAsync(cancellationToken);

            var orderedRecords = records
                .OrderBy(x => x.EffectiveFrom)
                .ToList();

            ValidateExistingPeriods(orderedRecords);

            var omanToday = DateTimeOffset.UtcNow
                .ToOffset(TimeSpan.FromHours(4))
                .Date;

            var effectiveFrom =
                settings.EffectiveFrom.Date;

            var latest = orderedRecords.LastOrDefault();

            if (latest != null)
            {
                if (effectiveFrom <= omanToday)
                {
                    throw new ArgumentException(
                        "New VAT configurations must take " +
                        "effect on a future business date.");
                }

                if (effectiveFrom <= latest.EffectiveFrom)
                {
                    throw new ArgumentException(
                        "The effective date must be later " +
                        "than the latest VAT configuration.");
                }

                if (latest.EffectiveTo.HasValue)
                {
                    throw new InvalidOperationException(
                        "The latest VAT configuration is " +
                        "not open-ended. Database review " +
                        "is required.");
                }

                if (latest.VatRate == settings.VatRate &&
                    latest.IsEnabled == settings.IsEnabled)
                {
                    throw new ArgumentException(
                        "The new VAT configuration is " +
                        "identical to the latest configuration.");
                }

                latest.EffectiveTo =
                    effectiveFrom.AddDays(-1);

                await _context.SaveChangesAsync(
                    cancellationToken);
            }

            settings.VatSettingsId = Guid.NewGuid();

            settings.EffectiveFrom = effectiveFrom;

            settings.EffectiveTo = null;

            _context.Set<VatSettings>().Add(settings);

            await _context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return settings;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }

    // =====================================================
    // VALIDATE EXISTING VAT PERIODS
    // =====================================================

    private static void ValidateExistingPeriods(
        IReadOnlyList<VatSettings> records)
    {
        for (var i = 0; i < records.Count; i++)
        {
            var current = records[i];

            if (current.VatRate < 0m ||
                current.VatRate > 100m ||
                current.VatRate !=
                    Math.Round(current.VatRate, 2))
            {
                throw new InvalidOperationException(
                    "An existing VAT rate is invalid.");
            }

            if (current.EffectiveFrom !=
                current.EffectiveFrom.Date)
            {
                throw new InvalidOperationException(
                    "VAT effective dates must not " +
                    "contain a time component.");
            }

            if (current.EffectiveTo.HasValue)
            {
                if (current.EffectiveTo.Value !=
                    current.EffectiveTo.Value.Date)
                {
                    throw new InvalidOperationException(
                        "VAT end dates must not " +
                        "contain a time component.");
                }

                if (current.EffectiveTo.Value <
                    current.EffectiveFrom)
                {
                    throw new InvalidOperationException(
                        "An existing VAT period is invalid.");
                }
            }

            if (i == 0)
                continue;

            var previous = records[i - 1];

            if (!previous.EffectiveTo.HasValue ||
                previous.EffectiveTo.Value >=
                    current.EffectiveFrom)
            {
                throw new InvalidOperationException(
                    "Overlapping VAT configurations exist.");
            }

            if (previous.EffectiveTo.Value.AddDays(1) !=
                current.EffectiveFrom)
            {
                throw new InvalidOperationException(
                    "A gap exists in VAT configuration history.");
            }
        }
    }
}