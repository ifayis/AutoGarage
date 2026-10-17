
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetAllAsync(
        string? search,
        long? categoryId,
        int page,
        int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        string? search,
        long? categoryId,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<Product?> GetByIdAsync(
        long productId,
        CancellationToken cancellationToken = default);

    Task<bool> ProductCodeExistsAsync(
        string productCode,
        long? excludeProductId = null,
        CancellationToken cancellationToken = default);

    Task<bool> CategoryExistsAsync(
        long categoryId,
        CancellationToken cancellationToken = default);

    Task<long> CreateAsync(
        Product product,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(
        Product product,
        CancellationToken cancellationToken = default);

    Task<bool> SoftDeleteAsync(
        long productId,
        long? deletedBy = null,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        long productId,
        CancellationToken cancellationToken = default);
}
