
using System.Data;
using AutoGarage.Application.Features.StoreRooms;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class StoreRoomRepository : IStoreRoomRepository
{
    private readonly AutoGarageDbContext _db;

    public StoreRoomRepository(AutoGarageDbContext db)
    {
        _db = db;
    }

    private IQueryable<StoreRoomResponse> BuildQuery()
    {
        return _db.StoreRooms
            .AsNoTracking()
            .Select(x => new StoreRoomResponse
            {
                StoreRoomId = x.StoreRoomId,
                RoomName = x.RoomName,
                Description = x.Description,

                TotalLocations = x.Locations.Count(
                                l => !l.IsDeleted),

                ActiveLocations = x.Locations.Count(
                                l => l.IsActive && !l.IsDeleted),

                IsActive = x.IsActive,
                IsDeleted = x.IsDeleted,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt,
                DeletedAt = x.DeletedAt
            });
    }

    public async Task<(
        IReadOnlyList<StoreRoomResponse> Items,
        int TotalCount)> GetAllAsync(
            string? search,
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

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.RoomName.Contains(term) ||
                (x.Description != null &&
                 x.Description.Contains(term)));
        }

        if (isActive.HasValue)
        {
            query = query.Where(x =>
                x.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var items = await query
            .OrderBy(x => x.RoomName)
            .ThenBy(x => x.StoreRoomId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<StoreRoomResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await BuildQuery()
            .FirstOrDefaultAsync(
                x => x.StoreRoomId == id && !x.IsDeleted,
                cancellationToken);
    }

    public async Task<StoreRoomResponse> CreateAsync(
        StoreRoomRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var roomName = request.RoomName.Trim();

        await EnsureUniqueNameAsync(
            roomName,
            null,
            cancellationToken);

        var now = DateTime.UtcNow;

        var room = new StoreRoom
        {
            StoreRoomId = Guid.NewGuid(),
            RoomName = roomName,
            Description = Clean(request.Description),
            IsActive = request.IsActive,
            IsDeleted = false,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.StoreRooms.Add(room);

        await _db.SaveChangesAsync(cancellationToken);

        var result = await BuildQuery()
            .SingleAsync(
                x => x.StoreRoomId == room.StoreRoomId,
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    public async Task<StoreRoomResponse?> UpdateAsync(
        Guid id,
        StoreRoomRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var room = await _db.StoreRooms
            .FirstOrDefaultAsync(
                x => x.StoreRoomId == id && !x.IsDeleted,
                cancellationToken);

        if (room is null)
            return null;

        var roomName = request.RoomName.Trim();

        await EnsureUniqueNameAsync(
            roomName,
            id,
            cancellationToken);

        if (!request.IsActive)
        {
            await EnsureNoActiveLocationsAsync(
                id,
                cancellationToken);
        }

        room.RoomName = roomName;
        room.Description = Clean(request.Description);
        room.IsActive = request.IsActive;
        room.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        var result = await BuildQuery()
            .SingleAsync(
                x => x.StoreRoomId == id,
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

        var room = await _db.StoreRooms
            .FirstOrDefaultAsync(
                x => x.StoreRoomId == id && !x.IsDeleted,
                cancellationToken);

        if (room is null)
            return false;

        await EnsureNoActiveLocationsAsync(
            id,
            cancellationToken);

        var now = DateTime.UtcNow;

        room.IsDeleted = true;
        room.IsActive = false;
        room.DeletedAt = now;
        room.UpdatedAt = now;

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

        var room = await _db.StoreRooms
            .FirstOrDefaultAsync(
                x => x.StoreRoomId == id && x.IsDeleted,
                cancellationToken);

        if (room is null)
            return false;

        await EnsureUniqueNameAsync(
            room.RoomName,
            id,
            cancellationToken);

        room.IsDeleted = false;
        room.IsActive = true;
        room.DeletedAt = null;
        room.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private async Task EnsureUniqueNameAsync(
        string roomName,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        var normalizedName = roomName.Trim().ToUpperInvariant();

        var exists = await _db.StoreRooms.AnyAsync(
            x => x.RoomName.ToUpper() == normalizedName &&
                 (!excludedId.HasValue ||
                  x.StoreRoomId != excludedId.Value),
            cancellationToken);

        if (exists)
        {
            throw new InvalidOperationException(
                "A store room with this name already exists. " +
                "Check deleted store rooms if necessary.");
        }
    }

    private async Task EnsureNoActiveLocationsAsync(
        Guid storeRoomId,
        CancellationToken cancellationToken)
    {
        var hasActiveLocations =
            await _db.StoreRoomLocations.AnyAsync(
                x => x.StoreRoomId == storeRoomId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);

        if (hasActiveLocations)
        {
            throw new InvalidOperationException(
                "The store room contains active locations. " +
                "Deactivate or remove those locations first.");
        }

        var hasProductAssignments =
            await _db.Set<ProductLocation>().AnyAsync(
                x => x.StoreRoomLocation != null &&
                     x.StoreRoomLocation.StoreRoomId == storeRoomId,
                cancellationToken);

        if (hasProductAssignments)
        {
            throw new InvalidOperationException(
                "The store room contains locations assigned " +
                "to products. Remove those assignments first.");
        }
    }

    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}