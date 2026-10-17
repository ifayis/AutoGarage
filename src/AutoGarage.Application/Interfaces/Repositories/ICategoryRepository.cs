
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        string? search,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<Category?> GetByIdAsync(
        long categoryId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByNameAsync(
        string categoryName,
        long? excludeCategoryId = null,
        CancellationToken cancellationToken = default);

    Task<long> CreateAsync(
        Category category,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(
        Category category,
        CancellationToken cancellationToken = default);

    Task<bool> SoftDeleteAsync(
        long categoryId,
        long? deletedBy = null,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        long categoryId,
        CancellationToken cancellationToken = default);

    Task<bool> HasProductsAsync(
        long categoryId,
        CancellationToken cancellationToken = default);
}
