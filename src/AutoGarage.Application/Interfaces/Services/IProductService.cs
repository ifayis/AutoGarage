
using AutoGarage.Application.Features.Products;

namespace AutoGarage.Application.Interfaces.Services;

public interface IProductService
{
    Task<ProductPagedResponse> GetAllAsync(
        string? search, Guid? categoryId, int page, int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<ProductResponse?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default);

    Task<ProductResponse> CreateAsync(
        ProductRequest request, long? userId,
        CancellationToken cancellationToken = default);

    Task<ProductResponse?> UpdateAsync(
        Guid id, ProductRequest request, long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id, long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id, long? userId,
        CancellationToken cancellationToken = default);
}
