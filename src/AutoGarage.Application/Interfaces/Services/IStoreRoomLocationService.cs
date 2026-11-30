
using AutoGarage.Application.Features.StoreRoomLocations;

namespace AutoGarage.Application.Interfaces.Services;

public interface IStoreRoomLocationService
{
    Task<StoreRoomLocationPagedResponse> GetAllAsync(
        string? search,
        Guid? storeRoomId,
        bool? isActive,
        bool includeDeleted,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<StoreRoomLocationResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<StoreRoomLocationResponse> CreateAsync(
        StoreRoomLocationRequest request,
        CancellationToken cancellationToken = default);

    Task<StoreRoomLocationResponse?> UpdateAsync(
        Guid id,
        StoreRoomLocationRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
