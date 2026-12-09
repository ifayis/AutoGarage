using System.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class InvoiceSettingsRepository
    : IInvoiceSettingsRepository
{
    private readonly AutoGarageDbContext _context;

    public InvoiceSettingsRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    // =====================================================
    // GET INVOICE SETTINGS
    // =====================================================

    public async Task<InvoiceSettings?> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var records = await _context
            .Set<InvoiceSettings>()
            .AsNoTracking()
            .Take(2)
            .ToListAsync(cancellationToken);

        if (records.Count > 1)
        {
            throw new InvalidOperationException(
                "Multiple invoice settings records exist. " +
                "Database correction is required.");
        }

        return records.SingleOrDefault();
    }

    // =====================================================
    // CREATE OR UPDATE INVOICE SETTINGS
    // =====================================================

    public async Task<InvoiceSettings> UpdateAsync(
        Action<InvoiceSettings> updateAction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updateAction);

        var strategy =
            _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var records = await _context
                .Set<InvoiceSettings>()
                .Take(2)
                .ToListAsync(cancellationToken);

            if (records.Count > 1)
            {
                throw new InvalidOperationException(
                    "Multiple invoice settings records exist. " +
                    "Database correction is required.");
            }

            var settings = records.SingleOrDefault();

            var now = DateTime.UtcNow;

            if (settings == null)
            {
                settings = new InvoiceSettings
                {
                    InvoiceSettingsId = Guid.NewGuid(),

                    CreatedAt = now,

                    UpdatedAt = now
                };

                _context.Set<InvoiceSettings>()
                    .Add(settings);
            }

            updateAction(settings);

            settings.UpdatedAt = now;

            await _context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return settings;
        });
    }
}