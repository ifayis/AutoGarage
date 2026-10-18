
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface ICategoryRepository
{
    Task<(IReadOnlyList<Category> Items, int TotalCount)> GetAllAsync(
        string? search, int page, int pageSize, bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<Category?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsByNameAsync(
        string name, Guid? excludeId = null,
        CancellationToken cancellationToken = default);

    Task<bool> HasProductsAsync(
        Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(
        Category category, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(
        CancellationToken cancellationToken = default);
}
