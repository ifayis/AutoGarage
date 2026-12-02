
using AutoGarage.Application.Features.ProductLocations;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IProductRepository
{
    Task<(IReadOnlyList<Product> Items, int TotalCount)> GetAllAsync(
        string? search,
        Guid? categoryId,
        int page,
        int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<Product?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> ProductCodeExistsAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default);

    Task<bool> CategoryExistsAsync(
        Guid categoryId,
        CancellationToken cancellationToken = default);

    Task<bool> BarcodeExistsAsync(
        string barcode,
        Guid? excludeProductId = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Product product,
        CancellationToken cancellationToken = default);

    Task RemoveBarcodeAsync(
        ProductBarcode barcode,
        CancellationToken cancellationToken = default);

    Task ValidateLocationsAsync(
        IReadOnlyCollection<Guid> locationIds,
        CancellationToken cancellationToken = default);

    Task SynchronizeLocationsAsync(
        Product product,
        IReadOnlyList<ProductLocationRequest> locations,
        CancellationToken cancellationToken = default);

    Task<T> ExecuteInTransactionAsync<T>(
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(
        CancellationToken cancellationToken = default);
}
