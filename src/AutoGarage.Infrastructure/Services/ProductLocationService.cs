
using AutoGarage.Application.Features.ProductLocations;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Infrastructure.Services;

public sealed class ProductLocationService
    : IProductLocationService
{
    private readonly IProductLocationRepository _repository;

    public ProductLocationService(
        IProductLocationRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<ProductLocationResponse>?>
        GetByProductIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default)
    {
        ValidateId(productId, nameof(productId));

        return await _repository.GetByProductIdAsync(
            productId,
            cancellationToken);
    }

    public async Task<ProductLocationResponse?> CreateAsync(
        Guid productId,
        ProductLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateId(productId, nameof(productId));
        ValidateRequest(request);

        return await _repository.CreateAsync(
            productId,
            request,
            cancellationToken);
    }

    public async Task<ProductLocationResponse?> UpdateAsync(
        Guid productId,
        Guid id,
        ProductLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateId(productId, nameof(productId));
        ValidateId(id, nameof(id));
        ValidateRequest(request);

        return await _repository.UpdateAsync(
            productId,
            id,
            request,
            cancellationToken);
    }

    public async Task<bool> SetPrimaryAsync(
        Guid productId,
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(productId, nameof(productId));
        ValidateId(id, nameof(id));

        return await _repository.SetPrimaryAsync(
            productId,
            id,
            cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        Guid productId,
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(productId, nameof(productId));
        ValidateId(id, nameof(id));

        return await _repository.DeleteAsync(
            productId,
            id,
            cancellationToken);
    }

    private static void ValidateRequest(
        ProductLocationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateId(
            request.StoreRoomLocationId,
            nameof(request.StoreRoomLocationId));
    }

    private static void ValidateId(
        Guid id,
        string parameterName)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid ID is required.",
                parameterName);
        }
    }
}
