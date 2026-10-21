
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class CustomerRepository : ICustomerRepository
{
    private readonly AutoGarageDbContext _context;

    public CustomerRepository(AutoGarageDbContext context)
    {
        _context = context;
    }

    public async Task<(IReadOnlyList<Customer> Items, int TotalCount)> GetAllAsync(
        string? search,
        bool includeDeleted,
        bool? isActive,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Customer> query = _context.Customers.AsNoTracking();

        // Hide soft-deleted customers from normal listing requests.
        if (!includeDeleted)
        {
            query = query.Where(x => !x.IsDeleted);
        }

        if (isActive.HasValue)
        {
            query = query.Where(x => x.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.CustomerName.Contains(term) ||
                (x.Email != null && x.Email.Contains(term)) ||
                (x.MobileNumber != null && x.MobileNumber.Contains(term)) ||
                (x.VATIN != null && x.VATIN.Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.CustomerName)
            .ThenBy(x => x.CustomerId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<Customer?> GetByIdAsync(
        Guid id,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        // Keep this query tracked so Update, Delete, and Restore
        // can persist entity changes through SaveChangesAsync().
        IQueryable<Customer> query = _context.Customers
            .Where(x => x.CustomerId == id);

        if (!includeDeleted)
        {
            query = query.Where(x => !x.IsDeleted);
        }

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return _context.Customers
            .AsNoTracking()
            .AnyAsync(
                x => x.CustomerId == id && !x.IsDeleted,
                cancellationToken);
    }

    public Task<bool> DuplicateExistsAsync(
        string? email,
        string? mobileNumber,
        Guid? excludeCustomerId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = string.IsNullOrWhiteSpace(email)
            ? null
            : email.Trim().ToUpperInvariant();

        var normalizedMobile = string.IsNullOrWhiteSpace(mobileNumber)
            ? null
            : mobileNumber.Trim();

        IQueryable<Customer> query = _context.Customers
            .AsNoTracking()
            .Where(x => !x.IsDeleted);

        if (excludeCustomerId.HasValue)
        {
            query = query.Where(
                x => x.CustomerId != excludeCustomerId.Value);
        }

        return query.AnyAsync(
            x =>
                (normalizedEmail != null &&
                 x.Email != null &&
                 x.Email.ToUpper() == normalizedEmail)
                ||
                (normalizedMobile != null &&
                 x.MobileNumber != null &&
                 x.MobileNumber == normalizedMobile),
            cancellationToken);
    }

    public async Task AddAsync(
        Customer customer,
        CancellationToken cancellationToken = default)
    {
        await _context.Customers.AddAsync(customer, cancellationToken);
    }

    public Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }
}
