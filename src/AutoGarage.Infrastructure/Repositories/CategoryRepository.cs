
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class CategoryRepository : ICategoryRepository
{
    private readonly AutoGarageDbContext _db;

    public CategoryRepository(AutoGarageDbContext db)
    {
        _db = db;
    }

    public async Task<(IReadOnlyList<Category> Items, int TotalCount)>
        GetAllAsync(
            string? search,
            int page,
            int pageSize,
            bool includeDeleted = false,
            CancellationToken cancellationToken = default)
    {
        var query = _db.Categories.AsNoTracking();

        query = includeDeleted
            ? query.Where(x => x.IsDeleted)
            : query.Where(x => !x.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.CategoryName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.CategoryName)
            .ThenBy(x => x.CategoryId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<Category?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default)
    {
        return _db.Categories
            .FirstOrDefaultAsync(
                x => x.CategoryId == id,
                cancellationToken);
    }

    public Task<bool> ExistsByNameAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = name.Trim().ToUpper();

        return _db.Categories.AnyAsync(
            x => !x.IsDeleted
                 && x.CategoryName.ToUpper() == normalized
                 && (!excludeId.HasValue || x.CategoryId != excludeId.Value),
            cancellationToken);
    }

    public Task<bool> HasProductsAsync(
        Guid id, CancellationToken cancellationToken = default)
    {
        return _db.Products.AnyAsync(
            x => x.CategoryId == id && !x.IsDeleted,
            cancellationToken);
    }

    public Task AddAsync(
        Category category, CancellationToken cancellationToken = default)
    {
        return _db.Categories.AddAsync(category, cancellationToken).AsTask();
    }

    public Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        return _db.SaveChangesAsync(cancellationToken);
    }
}
