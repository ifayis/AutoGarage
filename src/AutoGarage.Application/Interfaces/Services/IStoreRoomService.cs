
using AutoGarage.Application.Features.StoreRooms;

namespace AutoGarage.Application.Interfaces.Services;

public interface IStoreRoomService
{
    Task<StoreRoomPagedResponse> GetAllAsync(
        string? search,
        bool? isActive,
        bool includeDeleted,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<StoreRoomResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<StoreRoomResponse> CreateAsync(
        StoreRoomRequest request,
        CancellationToken cancellationToken = default);

    Task<StoreRoomResponse?> UpdateAsync(
        Guid id,
        StoreRoomRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}