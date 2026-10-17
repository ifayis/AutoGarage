
using AutoGarage.Application.Features.Categories;

namespace AutoGarage.Application.Interfaces.Services;

public interface ICategoryService
{
    Task<PagedResponse<CategoryResponse>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<CategoryResponse>> GetDeletedAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CategoryResponse?> GetByIdAsync(
        long categoryId,
        CancellationToken cancellationToken = default);

    Task<CategoryResponse> CreateAsync(
        CategoryRequest request,
        long? userId,
        CancellationToken cancellationToken = default);

    Task<CategoryResponse?> UpdateAsync(
        long categoryId,
        CategoryRequest request,
        long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        long categoryId,
        long? userId,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        long categoryId,
        CancellationToken cancellationToken = default);
}
