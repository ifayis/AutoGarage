using System.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class CompanySettingsRepository
    : ICompanySettingsRepository
{
    private readonly AutoGarageDbContext _context;

    public CompanySettingsRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    public async Task<CompanySettings?> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var records = await _context.CompanySettings
            .AsNoTracking()
            .Take(2)
            .ToListAsync(cancellationToken);

        if (records.Count > 1)
        {
            throw new InvalidOperationException(
                "Multiple company settings records exist. " +
                "Database correction is required.");
        }

        return records.SingleOrDefault();
    }

    public async Task<CompanySettings> UpdateAsync(
        Action<CompanySettings> updateAction,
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

            var records = await _context.CompanySettings
                .Take(2)
                .ToListAsync(cancellationToken);

            if (records.Count > 1)
            {
                throw new InvalidOperationException(
                    "Multiple company settings records exist. " +
                    "Database correction is required.");
            }

            var company = records.SingleOrDefault();

            var now = DateTime.UtcNow;

            if (company == null)
            {
                company = new CompanySettings
                {
                    CompanySettingsId = Guid.NewGuid(),

                    CompanyName = "AutoGarage",

                    Country = "Sultanate of Oman",

                    IsActive = true,

                    CreatedAt = now,

                    UpdatedAt = now
                };

                _context.CompanySettings.Add(company);
            }

            updateAction(company);

            company.IsActive = true;

            company.UpdatedAt = now;

            await _context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return company;
        });
    }
}