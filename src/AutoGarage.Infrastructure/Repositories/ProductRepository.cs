
using System.Data;
using AutoGarage.Application.Features.ProductLocations;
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

    private IQueryable<Product> BuildQuery()
    {
        return _db.Products
            .Include(x => x.Category)
            .Include(x => x.ProductBarcodes)
            .Include(x => x.StockBalances)
            .Include(x => x.ProductLocations)
                .ThenInclude(x => x.StoreRoomLocation)
                    .ThenInclude(x => x!.StoreRoom)
            .AsSplitQuery();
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
        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = BuildQuery().AsNoTracking();

        query = includeDeleted
            ? query.Where(x => x.IsDeleted)
            : query.Where(x => !x.IsDeleted);

        if (categoryId.HasValue)
        {
            query = query.Where(
                x => x.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.ProductCode.Contains(term) ||

                x.ProductName.Contains(term) ||

                (x.Brand != null &&
                 x.Brand.Contains(term)) ||

                x.ProductBarcodes.Any(b =>
                    b.Barcode.Contains(term)) ||

                x.ProductLocations.Any(p =>
                    p.StoreRoomLocation != null &&
                    (
                        p.StoreRoomLocation.LocationCode
                            .Contains(term) ||

                        (p.StoreRoomLocation.RackNumber != null &&
                         p.StoreRoomLocation.RackNumber
                             .Contains(term)) ||

                        (p.StoreRoomLocation.ShelfNumber != null &&
                         p.StoreRoomLocation.ShelfNumber
                             .Contains(term)) ||

                        (p.StoreRoomLocation.BinNumber != null &&
                         p.StoreRoomLocation.BinNumber
                             .Contains(term)) ||

                        (p.StoreRoomLocation.StoreRoom != null &&
                         p.StoreRoomLocation.StoreRoom.RoomName
                             .Contains(term))
                    )));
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
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return BuildQuery()
            .FirstOrDefaultAsync(
                x => x.ProductId == id,
                cancellationToken);
    }

    public Task<bool> ProductCodeExistsAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = code.Trim().ToUpper();

        return _db.Products.AnyAsync(
            x => x.ProductCode.ToUpper() == normalized &&
                 (!excludeId.HasValue ||
                  x.ProductId != excludeId.Value),
            cancellationToken);
    }

    public Task<bool> CategoryExistsAsync(
        Guid categoryId,
        CancellationToken cancellationToken = default)
    {
        return _db.Categories.AnyAsync(
            x => x.CategoryId == categoryId &&
                 x.IsActive &&
                 !x.IsDeleted,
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

    public async Task AddAsync(
        Product product,
        CancellationToken cancellationToken = default)
    {
        await _db.Products.AddAsync(
            product,
            cancellationToken);
    }

    public Task RemoveBarcodeAsync(
        ProductBarcode barcode,
        CancellationToken cancellationToken = default)
    {
        _db.ProductBarcodes.Remove(barcode);

        return Task.CompletedTask;
    }

    public async Task ValidateLocationsAsync(
        IReadOnlyCollection<Guid> locationIds,
        CancellationToken cancellationToken = default)
    {
        if (locationIds.Count == 0)
            return;

        var ids = locationIds.Distinct().ToArray();

        if (ids.Contains(Guid.Empty))
        {
            throw new InvalidOperationException(
                "A valid storage location ID is required.");
        }

        var validIds = await _db.StoreRoomLocations
            .AsNoTracking()
            .Where(x =>
                ids.Contains(x.StoreRoomLocationId) &&
                x.IsActive &&
                !x.IsDeleted &&
                x.StoreRoom != null &&
                x.StoreRoom.IsActive &&
                !x.StoreRoom.IsDeleted)
            .Select(x => x.StoreRoomLocationId)
            .ToListAsync(cancellationToken);

        var invalidIds = ids
            .Except(validIds)
            .ToList();

        if (invalidIds.Count > 0)
        {
            throw new InvalidOperationException(
                "One or more selected storage locations " +
                "or their store rooms are invalid, " +
                "inactive or deleted.");
        }
    }

    public async Task SynchronizeLocationsAsync(
        Product product,
        IReadOnlyList<ProductLocationRequest> locations,
        CancellationToken cancellationToken = default)
    {
        if (_db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Location synchronization requires " +
                "an active database transaction.");
        }

        var requestedIds = locations
            .Select(x => x.StoreRoomLocationId)
            .ToHashSet();

        if (requestedIds.Count != locations.Count)
        {
            throw new InvalidOperationException(
                "Duplicate storage locations are not allowed.");
        }

        if (locations.Count(x => x.IsPrimary) > 1)
        {
            throw new InvalidOperationException(
                "Only one primary storage location is allowed.");
        }

        await ValidateLocationsAsync(
            requestedIds,
            cancellationToken);

        var primaryLocationId = locations
            .FirstOrDefault(x => x.IsPrimary)
            ?.StoreRoomLocationId;

        if (!primaryLocationId.HasValue &&
            locations.Count > 0)
        {
            primaryLocationId =
                locations[0].StoreRoomLocationId;
        }

        var existingLocations = product.ProductLocations
            .ToList();

        var now = DateTime.UtcNow;

        // Clear the old primary before assigning a new one.
        foreach (var existing in existingLocations)
        {
            if (existing.IsPrimary &&
                existing.StoreRoomLocationId != primaryLocationId)
            {
                existing.IsPrimary = false;
                existing.UpdatedAt = now;
            }
        }

        // Remove assignments that are no longer requested.
        foreach (var existing in existingLocations)
        {
            if (!requestedIds.Contains(
                    existing.StoreRoomLocationId))
            {
                product.ProductLocations.Remove(existing);

                _db.ProductLocations.Remove(existing);
            }
        }

        // Save removal and primary clearing first.
        // The outer transaction protects these changes
        // and prevents partial updates.
        await _db.SaveChangesAsync(cancellationToken);

        foreach (var requested in locations)
        {
            var existing = product.ProductLocations
                .FirstOrDefault(x =>
                    x.StoreRoomLocationId ==
                    requested.StoreRoomLocationId);

            var isPrimary =
                requested.StoreRoomLocationId ==
                primaryLocationId;

            if (existing is null)
            {
                var assignment = new ProductLocation
                {
                    ProductLocationId = Guid.NewGuid(),

                    ProductId = product.ProductId,

                    StoreRoomLocationId =
                        requested.StoreRoomLocationId,

                    IsPrimary = isPrimary,

                    CreatedAt = now,
                    UpdatedAt = now
                };

                product.ProductLocations.Add(assignment);

                _db.ProductLocations.Add(assignment);
            }
            else
            {
                // Update the timestamp only when
                // the primary designation changes.
                if (existing.IsPrimary != isPrimary)
                {
                    existing.IsPrimary = isPrimary;
                    existing.UpdatedAt = now;
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        if (_db.Database.CurrentTransaction != null)
        {
            return await operation();
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var result = await operation();

            await transaction.CommitAsync(
                cancellationToken);

            return result;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            _db.ChangeTracker.Clear();

            throw;
        }
    }

    public Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        return _db.SaveChangesAsync(cancellationToken);
    }
}
