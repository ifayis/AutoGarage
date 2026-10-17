
using AutoGarage.Application.Features.Categories;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _repository;

    public CategoryService(ICategoryRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResponse<CategoryResponse>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(ref page, ref pageSize);

        var categories = await _repository.GetAllAsync(
            search, page, pageSize, false, cancellationToken);

        var totalCount = await _repository.CountAsync(
            search, false, cancellationToken);

        return CreatePagedResponse(categories, page, pageSize, totalCount);
    }

    public async Task<PagedResponse<CategoryResponse>> GetDeletedAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(ref page, ref pageSize);

        var categories = await _repository.GetAllAsync(
            search, page, pageSize, true, cancellationToken);

        var totalCount = await _repository.CountAsync(
            search, true, cancellationToken);

        return CreatePagedResponse(categories, page, pageSize, totalCount);
    }

    public async Task<CategoryResponse?> GetByIdAsync(
        long categoryId,
        CancellationToken cancellationToken = default)
    {
        if (categoryId <= 0)
            throw new ArgumentOutOfRangeException(nameof(categoryId));

        var category = await _repository.GetByIdAsync(
            categoryId, cancellationToken);

        return category is null ? null : Map(category);
    }

    public async Task<CategoryResponse> CreateAsync(
        CategoryRequest request,
        long? userId,
        CancellationToken cancellationToken = default)
    {
        var name = NormalizeName(request.CategoryName);

        if (await _repository.ExistsByNameAsync(
            name, null, cancellationToken))
        {
            throw new InvalidOperationException(
                "A category with this name already exists.");
        }

        var category = new Category
        {
            CategoryName = name,
            Description = NormalizeDescription(request.Description),
            IsActive = request.IsActive,
            CreatedBy = userId
        };

        var id = await _repository.CreateAsync(
            category, cancellationToken);

        var created = await _repository.GetByIdAsync(
            id, cancellationToken);

        if (created is null)
            throw new InvalidOperationException(
                "The category was created but could not be retrieved.");

        return Map(created);
    }

    public async Task<CategoryResponse?> UpdateAsync(
        long categoryId,
        CategoryRequest request,
        long? userId,
        CancellationToken cancellationToken = default)
    {
        if (categoryId <= 0)
            throw new ArgumentOutOfRangeException(nameof(categoryId));

        var existing = await _repository.GetByIdAsync(
            categoryId, cancellationToken);

        if (existing is null)
            return null;

        var name = NormalizeName(request.CategoryName);

        if (await _repository.ExistsByNameAsync(
            name, categoryId, cancellationToken))
        {
            throw new InvalidOperationException(
                "Another category with this name already exists.");
        }

        existing.CategoryName = name;
        existing.Description = NormalizeDescription(request.Description);
        existing.IsActive = request.IsActive;
        existing.UpdatedBy = userId;

        var updated = await _repository.UpdateAsync(
            existing, cancellationToken);

        if (!updated)
            return null;

        var result = await _repository.GetByIdAsync(
            categoryId, cancellationToken);

        return result is null ? null : Map(result);
    }

    public async Task<bool> DeleteAsync(
        long categoryId,
        long? userId,
        CancellationToken cancellationToken = default)
    {
        if (categoryId <= 0)
            throw new ArgumentOutOfRangeException(nameof(categoryId));

        var existing = await _repository.GetByIdAsync(
            categoryId, cancellationToken);

        if (existing is null)
            return false;

        if (await _repository.HasProductsAsync(
            categoryId, cancellationToken))
        {
            throw new InvalidOperationException(
                "This category cannot be deleted because products are assigned to it.");
        }

        return await _repository.SoftDeleteAsync(
            categoryId, userId, cancellationToken);
    }

    public async Task<bool> RestoreAsync(
        long categoryId,
        CancellationToken cancellationToken = default)
    {
        if (categoryId <= 0)
            throw new ArgumentOutOfRangeException(nameof(categoryId));

        return await _repository.RestoreAsync(
            categoryId, cancellationToken);
    }

    private static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Category name is required.");

        var name = value.Trim();

        if (name.Length < 2 || name.Length > 150)
            throw new ArgumentException(
                "Category name must contain between 2 and 150 characters.");

        return name;
    }

    private static string? NormalizeDescription(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var description = value.Trim();

        if (description.Length > 500)
            throw new ArgumentException(
                "Description cannot exceed 500 characters.");

        return description;
    }

    private static void ValidatePagination(ref int page, ref int pageSize)
    {
        if (page < 1)
            throw new ArgumentException("Page must be at least 1.");

        if (pageSize < 1 || pageSize > 100)
            throw new ArgumentException(
                "Page size must be between 1 and 100.");
    }

    private static PagedResponse<CategoryResponse> CreatePagedResponse(
        IReadOnlyList<Category> categories,
        int page,
        int pageSize,
        int totalCount)
    {
        return new PagedResponse<CategoryResponse>
        {
            Items = categories.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    private static CategoryResponse Map(Category category)
    {
        return new CategoryResponse
        {
            CategoryId = category.CategoryId,
            CategoryName = category.CategoryName,
            Description = category.Description,
            IsActive = category.IsActive,
            CreatedAt = category.CreatedAt,
            UpdatedAt = category.UpdatedAt,
            IsDeleted = category.IsDeleted,
            DeletedAt = category.DeletedAt
        };
    }
}
