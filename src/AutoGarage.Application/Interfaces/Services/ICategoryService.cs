
using AutoGarage.Application.Features.Categories;

namespace AutoGarage.Application.Interfaces.Services;

public interface ICategoryService
{
    Task<CategoryPagedResponse> GetAllAsync(
        string? search, int page, int pageSize, bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<CategoryResponse?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default);

    Task<CategoryResponse> CreateAsync(
        CategoryRequest request, long? userId,
        CancellationToken cancellationToken = default);

    Task<CategoryResponse?> UpdateAsync(
        Guid id, CategoryRequest request, long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id, long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id, long? userId,
        CancellationToken cancellationToken = default);
}
