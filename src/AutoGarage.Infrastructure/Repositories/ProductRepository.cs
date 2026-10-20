
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class ProductRepository : IProductRepository
{
    private readonly AutoGarageDbContext _db;

    public ProductRepository(AutoGarageDbContext db)
    {
        _db = db;
    }

    public async Task<(IReadOnlyList<Product> Items, int TotalCount)>
        GetAllAsync(
            string? search,
            Guid? categoryId,
            int page,
            int pageSize,
            bool includeDeleted = false,
            CancellationToken cancellationToken = default)
    {
        var query = _db.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.ProductBarcodes)
            .Include(x => x.StockBalances)
            .AsQueryable();

        query = includeDeleted
            ? query.Where(x => x.IsDeleted)
            : query.Where(x => !x.IsDeleted);

        if (categoryId.HasValue)
            query = query.Where(x => x.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.ProductCode.Contains(term) ||
                x.ProductName.Contains(term) ||
                (x.PartName != null && x.PartName.Contains(term)) ||
                (x.CarCompany != null && x.CarCompany.Contains(term)) ||
                x.ProductBarcodes.Any(b => b.Barcode.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.ProductName)
            .ThenBy(x => x.ProductId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<Product?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default)
    {
        return _db.Products
            .Include(x => x.Category)
            .Include(x => x.ProductBarcodes)
            .Include(x => x.StockBalances)
            .FirstOrDefaultAsync(
                x => x.ProductId == id, cancellationToken);
    }

    public Task<bool> ProductCodeExistsAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = code.Trim().ToUpper();

        return _db.Products.AnyAsync(
            x => x.ProductCode.ToUpper() == normalized &&
                 (!excludeId.HasValue || x.ProductId != excludeId.Value),
            cancellationToken);
    }

    public Task<bool> CategoryExistsAsync(
        Guid categoryId, CancellationToken cancellationToken = default)
    {
        return _db.Categories.AnyAsync(
            x => x.CategoryId == categoryId &&
                 x.IsActive && !x.IsDeleted,
            cancellationToken);
    }

    public Task<bool> BarcodeExistsAsync(
        string barcode,
        Guid? excludeProductId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = barcode.Trim();

        return _db.ProductBarcodes.AnyAsync(
            x => x.Barcode == normalized &&
                 (!excludeProductId.HasValue ||
                  x.ProductId != excludeProductId.Value),
            cancellationToken);
    }

    public Task AddAsync(
        Product product, CancellationToken cancellationToken = default)
    {
        return _db.Products.AddAsync(product, cancellationToken).AsTask();
    }


    public Task RemoveBarcodeAsync(
        ProductBarcode barcode,
        CancellationToken cancellationToken = default)
    {
        _db.ProductBarcodes.Remove(barcode);
        return Task.CompletedTask;
    }


    public Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        return _db.SaveChangesAsync(cancellationToken);
    }
}
