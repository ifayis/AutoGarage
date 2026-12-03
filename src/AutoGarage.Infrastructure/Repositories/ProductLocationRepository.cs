
using System.Data;
using AutoGarage.Application.Features.ProductLocations;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class ProductLocationRepository
    : IProductLocationRepository
{
    private readonly AutoGarageDbContext _db;

    public ProductLocationRepository(
        AutoGarageDbContext db)
    {
        _db = db;
    }

    private IQueryable<ProductLocationResponse> BuildQuery()
    {
        return _db.ProductLocations
            .AsNoTracking()
            .Select(x => new ProductLocationResponse
            {
                ProductLocationId = x.ProductLocationId,
                ProductId = x.ProductId,

                ProductCode = x.Product!.ProductCode,
                ProductName = x.Product.ProductName,

                StoreRoomId =
                    x.StoreRoomLocation!.StoreRoomId,

                RoomName =
                    x.StoreRoomLocation.StoreRoom!.RoomName,

                StoreRoomLocationId =
                    x.StoreRoomLocationId,

                LocationCode =
                    x.StoreRoomLocation.LocationCode,

                RackNumber =
                    x.StoreRoomLocation.RackNumber,

                ShelfNumber =
                    x.StoreRoomLocation.ShelfNumber,

                BinNumber =
                    x.StoreRoomLocation.BinNumber,

                LocationNotes =
                    x.StoreRoomLocation.LocationNotes,

                IsPrimary = x.IsPrimary,
                CreatedAt = x.CreatedAt
            });
    }

    public async Task<IReadOnlyList<ProductLocationResponse>?>
        GetByProductIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
    {
        var productExists = await _db.Products.AnyAsync(
            x => x.ProductId == productId &&
                 !x.IsDeleted,
            cancellationToken);

        if (!productExists)
            return null;

        return await BuildQuery()
            .Where(x => x.ProductId == productId)
            .OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.RoomName)
            .ThenBy(x => x.LocationCode)
            .ToListAsync(cancellationToken);
    }

    public async Task<ProductLocationResponse?> CreateAsync(
        Guid productId,
        ProductLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        if (!await EnsureActiveProductAsync(
                productId, cancellationToken))
        {
            return null;
        }

        await EnsureActiveLocationAsync(
            request.StoreRoomLocationId,
            cancellationToken);

        await EnsureUniqueAssignmentAsync(
            productId,
            request.StoreRoomLocationId,
            null,
            cancellationToken);

        var hasPrimary = await _db.ProductLocations.AnyAsync(
            x => x.ProductId == productId &&
                 x.IsPrimary,
            cancellationToken);

        var makePrimary = request.IsPrimary || !hasPrimary;

        if (makePrimary && hasPrimary)
        {
            await ClearPrimaryAsync(
                productId,
                cancellationToken);
        }

        var now = DateTime.UtcNow;

        var assignment = new ProductLocation
        {
            ProductLocationId = Guid.NewGuid(),
            ProductId = productId,

            StoreRoomLocationId =
                request.StoreRoomLocationId,

            IsPrimary = makePrimary,

            CreatedAt = now,
            UpdatedAt = now
        };

        _db.ProductLocations.Add(assignment);

        await _db.SaveChangesAsync(cancellationToken);

        var result = await BuildQuery()
            .SingleAsync(
                x => x.ProductLocationId ==
                     assignment.ProductLocationId,
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    public async Task<ProductLocationResponse?> UpdateAsync(
        Guid productId,
        Guid id,
        ProductLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        if (!await EnsureActiveProductAsync(
                productId, cancellationToken))
        {
            return null;
        }

        var assignment = await _db.ProductLocations
            .FirstOrDefaultAsync(
                x => x.ProductLocationId == id &&
                     x.ProductId == productId,
                cancellationToken);

        if (assignment is null)
            return null;

        await EnsureActiveLocationAsync(
            request.StoreRoomLocationId,
            cancellationToken);

        await EnsureUniqueAssignmentAsync(
            productId,
            request.StoreRoomLocationId,
            id,
            cancellationToken);

        var hasOtherPrimary =
            await _db.ProductLocations.AnyAsync(
                x => x.ProductId == productId &&
                     x.ProductLocationId != id &&
                     x.IsPrimary,
                cancellationToken);

        var makePrimary =
            request.IsPrimary ||
            assignment.IsPrimary ||
            !hasOtherPrimary;

        if (makePrimary && hasOtherPrimary)
        {
            await ClearPrimaryAsync(
                productId,
                cancellationToken);
        }

        // Update the audit timestamp only when
        // the assignment has actually changed.
        if (assignment.StoreRoomLocationId !=
                request.StoreRoomLocationId ||
            assignment.IsPrimary != makePrimary)
        {
            assignment.StoreRoomLocationId =
                request.StoreRoomLocationId;

            assignment.IsPrimary = makePrimary;

            assignment.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);

        var result = await BuildQuery()
            .SingleAsync(
                x => x.ProductLocationId == id,
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    public async Task<bool> SetPrimaryAsync(
        Guid productId,
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        if (!await EnsureActiveProductAsync(
                productId, cancellationToken))
        {
            return false;
        }

        var assignment = await _db.ProductLocations
            .FirstOrDefaultAsync(
                x => x.ProductLocationId == id &&
                     x.ProductId == productId,
                cancellationToken);

        if (assignment is null)
            return false;

        await EnsureActiveLocationAsync(
            assignment.StoreRoomLocationId,
            cancellationToken);

        if (!assignment.IsPrimary)
        {
            await ClearPrimaryAsync(
                productId,
                cancellationToken);

            assignment.IsPrimary = true;
            assignment.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    public async Task<bool> DeleteAsync(
        Guid productId,
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var assignment = await _db.ProductLocations
            .FirstOrDefaultAsync(
                x => x.ProductLocationId == id &&
                     x.ProductId == productId,
                cancellationToken);

        if (assignment is null)
            return false;

        var wasPrimary = assignment.IsPrimary;

        _db.ProductLocations.Remove(assignment);

        await _db.SaveChangesAsync(cancellationToken);

        var hasPrimary = await _db.ProductLocations.AnyAsync(
            x => x.ProductId == productId &&
                 x.IsPrimary,
            cancellationToken);

        if (wasPrimary || !hasPrimary)
        {
            var nextPrimary = await _db.ProductLocations
                .Where(x => x.ProductId == productId)
                .OrderBy(x => x.CreatedAt)
                .ThenBy(x => x.ProductLocationId)
                .FirstOrDefaultAsync(cancellationToken);

            if (nextPrimary != null && !hasPrimary)
            {
                await EnsureActiveLocationAsync(
                    nextPrimary.StoreRoomLocationId,
                    cancellationToken);

                nextPrimary.IsPrimary = true;
                nextPrimary.UpdatedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync(
                    cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private async Task<bool> EnsureActiveProductAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var product = await _db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ProductId == productId &&
                     !x.IsDeleted,
                cancellationToken);

        if (product is null)
            return false;

        if (!product.IsActive)
        {
            throw new InvalidOperationException(
                "The selected product is inactive.");
        }

        return true;
    }

    private async Task EnsureActiveLocationAsync(
        Guid locationId,
        CancellationToken cancellationToken)
    {
        var exists = await _db.StoreRoomLocations.AnyAsync(
            x => x.StoreRoomLocationId == locationId &&
                 x.IsActive &&
                 !x.IsDeleted &&
                 x.StoreRoom != null &&
                 x.StoreRoom.IsActive &&
                 !x.StoreRoom.IsDeleted,
            cancellationToken);

        if (!exists)
        {
            throw new InvalidOperationException(
                "The selected storage location or its store " +
                "room is invalid, inactive or deleted.");
        }
    }

    private async Task EnsureUniqueAssignmentAsync(
        Guid productId,
        Guid locationId,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        var exists = await _db.ProductLocations.AnyAsync(
            x => x.ProductId == productId &&
                 x.StoreRoomLocationId == locationId &&
                 (!excludedId.HasValue ||
                  x.ProductLocationId != excludedId.Value),
            cancellationToken);

        if (exists)
        {
            throw new InvalidOperationException(
                "The product is already assigned " +
                "to this storage location.");
        }
    }

    private async Task ClearPrimaryAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var primaryLocations = await _db.ProductLocations
            .Where(x => x.ProductId == productId &&
                        x.IsPrimary)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;

        foreach (var location in primaryLocations)
        {
            location.IsPrimary = false;
            location.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}
