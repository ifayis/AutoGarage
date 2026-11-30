
using AutoGarage.Application.Features.StoreRooms;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Infrastructure.Services;

public sealed class StoreRoomService : IStoreRoomService
{
    private readonly IStoreRoomRepository _repository;

    public StoreRoomService(
        IStoreRoomRepository repository)
    {
        _repository = repository;
    }

    public async Task<StoreRoomPagedResponse> GetAllAsync(
        string? search,
        bool? isActive,
        bool includeDeleted,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _repository.GetAllAsync(
            search,
            isActive,
            includeDeleted,
            page,
            pageSize,
            cancellationToken);

        return new StoreRoomPagedResponse
        {
            Items = result.Items.ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task<StoreRoomResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        return await _repository.GetByIdAsync(
            id,
            cancellationToken);
    }

    public async Task<StoreRoomResponse> CreateAsync(
        StoreRoomRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        return await _repository.CreateAsync(
            request,
            cancellationToken);
    }

    public async Task<StoreRoomResponse?> UpdateAsync(
        Guid id,
        StoreRoomRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);
        ValidateRequest(request);

        return await _repository.UpdateAsync(
            id,
            request,
            cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        return await _repository.DeleteAsync(
            id,
            cancellationToken);
    }

    public async Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        return await _repository.RestoreAsync(
            id,
            cancellationToken);
    }

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid store room ID is required.");
        }
    }

    private static void ValidateRequest(
        StoreRoomRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.RoomName))
        {
            throw new ArgumentException(
                "Store room name is required.");
        }

        var roomName = request.RoomName.Trim();

        if (roomName.Length < 2 || roomName.Length > 150)
        {
            throw new ArgumentException(
                "Store room name must contain " +
                "between 2 and 150 characters.");
        }

        if (request.Description?.Length > 1000)
        {
            throw new ArgumentException(
                "Description cannot exceed 1000 characters.");
        }

        request.RoomName = roomName;

        request.Description =
            string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim();
    }
}