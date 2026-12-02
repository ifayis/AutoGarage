
using AutoGarage.Application.Features.ProductLocations;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IProductLocationRepository
{
    Task<IReadOnlyList<ProductLocationResponse>?> GetByProductIdAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<ProductLocationResponse?> CreateAsync(
        Guid productId,
        ProductLocationRequest request,
        CancellationToken cancellationToken = default);

    Task<ProductLocationResponse?> UpdateAsync(
        Guid productId,
        Guid id,
        ProductLocationRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> SetPrimaryAsync(
        Guid productId,
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid productId,
        Guid id,
        CancellationToken cancellationToken = default);
}
