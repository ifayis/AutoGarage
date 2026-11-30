
using AutoGarage.Application.Features.StoreRoomLocations;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Infrastructure.Services;

public sealed class StoreRoomLocationService
    : IStoreRoomLocationService
{
    private readonly IStoreRoomLocationRepository _repository;

    public StoreRoomLocationService(
        IStoreRoomLocationRepository repository)
    {
        _repository = repository;
    }

    public async Task<StoreRoomLocationPagedResponse> GetAllAsync(
        string? search,
        Guid? storeRoomId,
        bool? isActive,
        bool includeDeleted,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (storeRoomId == Guid.Empty)
        {
            throw new ArgumentException(
                "Store room ID cannot be empty.");
        }

        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _repository.GetAllAsync(
            search,
            storeRoomId,
            isActive,
            includeDeleted,
            page,
            pageSize,
            cancellationToken);

        return new StoreRoomLocationPagedResponse
        {
            Items = result.Items.ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task<StoreRoomLocationResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        return await _repository.GetByIdAsync(
            id,
            cancellationToken);
    }

    public async Task<StoreRoomLocationResponse> CreateAsync(
        StoreRoomLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        return await _repository.CreateAsync(
            request,
            cancellationToken);
    }

    public async Task<StoreRoomLocationResponse?> UpdateAsync(
        Guid id,
        StoreRoomLocationRequest request,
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
                "A valid store room location ID is required.");
        }
    }

    private static void ValidateRequest(
        StoreRoomLocationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.StoreRoomId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid store room ID is required.");
        }

        if (string.IsNullOrWhiteSpace(request.LocationCode))
        {
            throw new ArgumentException(
                "Location code is required.");
        }

        request.LocationCode =
            request.LocationCode.Trim().ToUpperInvariant();

        request.RackNumber = Clean(request.RackNumber);
        request.ShelfNumber = Clean(request.ShelfNumber);
        request.BinNumber = Clean(request.BinNumber);
        request.LocationNotes = Clean(request.LocationNotes);

        ValidateLength(
            request.LocationCode, 100, "Location code");

        ValidateLength(
            request.RackNumber, 50, "Rack number");

        ValidateLength(
            request.ShelfNumber, 50, "Shelf number");

        ValidateLength(
            request.BinNumber, 50, "Bin number");

        ValidateLength(
            request.LocationNotes, 1000, "Location notes");
    }

    private static void ValidateLength(
        string? value,
        int maximumLength,
        string fieldName)
    {
        if (value?.Length > maximumLength)
        {
            throw new ArgumentException(
                $"{fieldName} cannot exceed " +
                $"{maximumLength} characters.");
        }
    }

    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
