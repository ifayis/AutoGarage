
using AutoGarage.Application.Features.Products;

namespace AutoGarage.Application.Interfaces.Services;

public interface IProductService
{
    Task<ProductPagedResponse> GetAllAsync(
        string? search,
        long? categoryId,
        int page,
        int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<ProductResponse?> GetByIdAsync(
        long productId,
        CancellationToken cancellationToken = default);

    Task<long> CreateAsync(
        ProductRequest request,
        long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(
        long productId,
        ProductRequest request,
        long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> SoftDeleteAsync(
        long productId,
        long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        long productId,
        CancellationToken cancellationToken = default);
}
