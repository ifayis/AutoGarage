using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class SupplierRepository : ISupplierRepository
{
    private readonly AutoGarageDbContext _db;
    public SupplierRepository(AutoGarageDbContext db) => _db = db;

    public async Task<(IReadOnlyList<Supplier> Items, int TotalCount)> GetAllAsync(
        string? search, int page, int pageSize, bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Suppliers.AsNoTracking();
        query = includeDeleted ? query.Where(x => x.IsDeleted) : query.Where(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.CompanyName.Contains(term) ||
                (x.ContactPerson != null && x.ContactPerson.Contains(term)) ||
                (x.Mobile != null && x.Mobile.Contains(term)) ||
                (x.Email != null && x.Email.Contains(term)) ||
                (x.VATIN != null && x.VATIN.Contains(term)) ||
                (x.CRNumber != null && x.CRNumber.Contains(term)));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.CompanyName).ThenBy(x => x.SupplierId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<Supplier?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Suppliers.FirstOrDefaultAsync(x => x.SupplierId == id, cancellationToken);

    public Task<bool> ExistsByCompanyNameAsync(string companyName, Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = companyName.Trim().ToUpper();
        return _db.Suppliers.AnyAsync(x => !x.IsDeleted && x.CompanyName.ToUpper() == normalized &&
            (!excludeId.HasValue || x.SupplierId != excludeId.Value), cancellationToken);
    }

    public Task<bool> HasPurchasesAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Purchases.AnyAsync(x => x.SupplierId == id && !x.IsDeleted, cancellationToken);

    public Task AddAsync(Supplier supplier, CancellationToken cancellationToken = default) =>
        _db.Suppliers.AddAsync(supplier, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _db.SaveChangesAsync(cancellationToken);
}
