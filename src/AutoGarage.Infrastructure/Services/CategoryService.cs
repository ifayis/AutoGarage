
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

    public async Task<CategoryPagedResponse> GetAllAsync(
        string? search, int page, int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var (items, total) = await _repository.GetAllAsync(
            search, page, pageSize, includeDeleted, cancellationToken);

        return new CategoryPagedResponse
        {
            Items = items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<CategoryResponse?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _repository.GetByIdAsync(id, cancellationToken);

        return category is null || category.IsDeleted ? null : Map(category);
    }

    public async Task<CategoryResponse> CreateAsync(
        CategoryRequest request, long? userId,
        CancellationToken cancellationToken = default)
    {
        var name = request.CategoryName.Trim();

        if (await _repository.ExistsByNameAsync(
                name, null, cancellationToken))
        {
            throw new InvalidOperationException(
                "A category with this name already exists.");
        }

        var category = new Category
        {
            CategoryId = Guid.NewGuid(),
            CategoryName = name,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };

        await _repository.AddAsync(category, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return Map(category);
    }

    public async Task<CategoryResponse?> UpdateAsync(
        Guid id, CategoryRequest request, long? userId,
        CancellationToken cancellationToken = default)
    {
        var category = await _repository.GetByIdAsync(id, cancellationToken);

        if (category is null || category.IsDeleted)
            return null;

        var name = request.CategoryName.Trim();

        if (await _repository.ExistsByNameAsync(
                name, id, cancellationToken))
        {
            throw new InvalidOperationException(
                "A category with this name already exists.");
        }

        category.CategoryName = name;
        category.IsActive = request.IsActive;
        category.UpdatedAt = DateTime.UtcNow;
        category.UpdatedBy = userId;

        await _repository.SaveChangesAsync(cancellationToken);

        return Map(category);
    }

    public async Task<bool> DeleteAsync(
        Guid id, long? userId,
        CancellationToken cancellationToken = default)
    {
        var category = await _repository.GetByIdAsync(id, cancellationToken);

        if (category is null || category.IsDeleted)
            return false;

        if (await _repository.HasProductsAsync(id, cancellationToken))
        {
            throw new InvalidOperationException(
                "This category has products. Move or remove those products before deleting it.");
        }

        category.IsDeleted = true;
        category.IsActive = false;
        category.DeletedAt = DateTime.UtcNow;
        category.DeletedBy = userId;
        category.UpdatedAt = DateTime.UtcNow;
        category.UpdatedBy = userId;

        await _repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RestoreAsync(
        Guid id, long? userId,
        CancellationToken cancellationToken = default)
    {
        var category = await _repository.GetByIdAsync(id, cancellationToken);

        if (category is null || !category.IsDeleted)
            return false;

        if (await _repository.ExistsByNameAsync(
                category.CategoryName, id, cancellationToken))
        {
            throw new InvalidOperationException(
                "Another category already uses this name. Rename that category before restoring.");
        }

        category.IsDeleted = false;
        category.IsActive = true;
        category.DeletedAt = null;
        category.DeletedBy = null;
        category.UpdatedAt = DateTime.UtcNow;
        category.UpdatedBy = userId;

        await _repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static CategoryResponse Map(Category x) => new()
    {
        CategoryId = x.CategoryId,
        CategoryName = x.CategoryName,
        IsActive = x.IsActive,
        CreatedAt = x.CreatedAt
    };
}
