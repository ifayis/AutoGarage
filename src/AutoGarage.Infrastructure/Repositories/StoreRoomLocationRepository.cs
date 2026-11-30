
using System.Data;
using AutoGarage.Application.Features.StoreRoomLocations;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class StoreRoomLocationRepository
    : IStoreRoomLocationRepository
{
    private readonly AutoGarageDbContext _db;

    public StoreRoomLocationRepository(
        AutoGarageDbContext db)
    {
        _db = db;
    }

    private IQueryable<StoreRoomLocationResponse> BuildQuery()
    {
        return _db.StoreRoomLocations
            .AsNoTracking()
            .Select(x => new StoreRoomLocationResponse
            {
                StoreRoomLocationId = x.StoreRoomLocationId,
                StoreRoomId = x.StoreRoomId,

                RoomName = x.StoreRoom != null
                    ? x.StoreRoom.RoomName
                    : null,

                LocationCode = x.LocationCode,
                RackNumber = x.RackNumber,
                ShelfNumber = x.ShelfNumber,
                BinNumber = x.BinNumber,
                LocationNotes = x.LocationNotes,

                AssignedProductCount = _db.Set<ProductLocation>()
                    .Count(p =>
                        p.StoreRoomLocationId ==
                        x.StoreRoomLocationId),

                IsActive = x.IsActive,
                IsDeleted = x.IsDeleted,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt,
                DeletedAt = x.DeletedAt
            });
    }

    public async Task<(
        IReadOnlyList<StoreRoomLocationResponse> Items,
        int TotalCount)> GetAllAsync(
            string? search,
            Guid? storeRoomId,
            bool? isActive,
            bool includeDeleted,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var query = BuildQuery();

        query = includeDeleted
            ? query.Where(x => x.IsDeleted)
            : query.Where(x => !x.IsDeleted);

        if (storeRoomId.HasValue)
        {
            query = query.Where(x =>
                x.StoreRoomId == storeRoomId.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(x =>
                x.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.LocationCode.Contains(term) ||

                (x.RoomName != null &&
                 x.RoomName.Contains(term)) ||

                (x.RackNumber != null &&
                 x.RackNumber.Contains(term)) ||

                (x.ShelfNumber != null &&
                 x.ShelfNumber.Contains(term)) ||

                (x.BinNumber != null &&
                 x.BinNumber.Contains(term)) ||

                (x.LocationNotes != null &&
                 x.LocationNotes.Contains(term)));
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var items = await query
            .OrderBy(x => x.RoomName)
            .ThenBy(x => x.LocationCode)
            .ThenBy(x => x.StoreRoomLocationId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<StoreRoomLocationResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await BuildQuery()
            .FirstOrDefaultAsync(
                x => x.StoreRoomLocationId == id &&
                     !x.IsDeleted,
                cancellationToken);
    }

    public async Task<StoreRoomLocationResponse> CreateAsync(
        StoreRoomLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        await EnsureActiveStoreRoomAsync(
            request.StoreRoomId,
            cancellationToken);

        var locationCode = NormalizeCode(
            request.LocationCode);

        await EnsureUniqueCodeAsync(
            request.StoreRoomId,
            locationCode,
            null,
            cancellationToken);

        var now = DateTime.UtcNow;

        var location = new StoreRoomLocation
        {
            StoreRoomLocationId = Guid.NewGuid(),
            StoreRoomId = request.StoreRoomId,
            LocationCode = locationCode,

            RackNumber = Clean(request.RackNumber),
            ShelfNumber = Clean(request.ShelfNumber),
            BinNumber = Clean(request.BinNumber),
            LocationNotes = Clean(request.LocationNotes),

            IsActive = request.IsActive,
            IsDeleted = false,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.StoreRoomLocations.Add(location);

        await _db.SaveChangesAsync(cancellationToken);

        var result = await BuildQuery()
            .SingleAsync(
                x => x.StoreRoomLocationId ==
                     location.StoreRoomLocationId,
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    public async Task<StoreRoomLocationResponse?> UpdateAsync(
        Guid id,
        StoreRoomLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var location = await _db.StoreRoomLocations
            .FirstOrDefaultAsync(
                x => x.StoreRoomLocationId == id &&
                     !x.IsDeleted,
                cancellationToken);

        if (location is null)
            return null;

        await EnsureActiveStoreRoomAsync(
            request.StoreRoomId,
            cancellationToken);

        var locationCode = NormalizeCode(
            request.LocationCode);

        await EnsureUniqueCodeAsync(
            request.StoreRoomId,
            locationCode,
            id,
            cancellationToken);

        if (!request.IsActive ||
            location.StoreRoomId != request.StoreRoomId)
        {
            await EnsureNoProductAssignmentsAsync(
                id,
                cancellationToken);
        }

        location.StoreRoomId = request.StoreRoomId;
        location.LocationCode = locationCode;

        location.RackNumber = Clean(request.RackNumber);
        location.ShelfNumber = Clean(request.ShelfNumber);
        location.BinNumber = Clean(request.BinNumber);
        location.LocationNotes = Clean(request.LocationNotes);

        location.IsActive = request.IsActive;
        location.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        var result = await BuildQuery()
            .SingleAsync(
                x => x.StoreRoomLocationId == id,
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var location = await _db.StoreRoomLocations
            .FirstOrDefaultAsync(
                x => x.StoreRoomLocationId == id &&
                     !x.IsDeleted,
                cancellationToken);

        if (location is null)
            return false;

        await EnsureNoProductAssignmentsAsync(
            id,
            cancellationToken);

        var now = DateTime.UtcNow;

        location.IsDeleted = true;
        location.IsActive = false;
        location.DeletedAt = now;
        location.UpdatedAt = now;

        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    public async Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var location = await _db.StoreRoomLocations
            .FirstOrDefaultAsync(
                x => x.StoreRoomLocationId == id &&
                     x.IsDeleted,
                cancellationToken);

        if (location is null)
            return false;

        await EnsureActiveStoreRoomAsync(
            location.StoreRoomId,
            cancellationToken);

        await EnsureUniqueCodeAsync(
            location.StoreRoomId,
            location.LocationCode,
            id,
            cancellationToken);

        location.IsDeleted = false;
        location.IsActive = true;
        location.DeletedAt = null;
        location.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private async Task EnsureActiveStoreRoomAsync(
        Guid storeRoomId,
        CancellationToken cancellationToken)
    {
        var exists = await _db.StoreRooms.AnyAsync(
            x => x.StoreRoomId == storeRoomId &&
                 x.IsActive &&
                 !x.IsDeleted,
            cancellationToken);

        if (!exists)
        {
            throw new InvalidOperationException(
                "The selected store room does not exist, " +
                "is inactive or has been deleted.");
        }
    }

    private async Task EnsureUniqueCodeAsync(
        Guid storeRoomId,
        string locationCode,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        var normalizedCode = NormalizeCode(locationCode);

        var exists = await _db.StoreRoomLocations.AnyAsync(
            x => x.StoreRoomId == storeRoomId &&
                 x.LocationCode.ToUpper() == normalizedCode &&
                 (!excludedId.HasValue ||
                  x.StoreRoomLocationId != excludedId.Value),
            cancellationToken);

        if (exists)
        {
            throw new InvalidOperationException(
                "This location code already exists " +
                "in the selected store room. " +
                "Check deleted locations if necessary.");
        }
    }

    private async Task EnsureNoProductAssignmentsAsync(
        Guid locationId,
        CancellationToken cancellationToken)
    {
        var hasAssignments =
            await _db.Set<ProductLocation>().AnyAsync(
                x => x.StoreRoomLocationId == locationId,
                cancellationToken);

        if (hasAssignments)
        {
            throw new InvalidOperationException(
                "This location is assigned to one or more products. " +
                "Remove those assignments first.");
        }
    }

    private static string NormalizeCode(string value)
    {
        return value.Trim().ToUpperInvariant();
    }

    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
