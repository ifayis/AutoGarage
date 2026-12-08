using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Application.Features.ExpenseCategories;

public sealed class ExpenseCategoryService
    : IExpenseCategoryService
{
    private readonly IExpenseCategoryRepository _repository;

    public ExpenseCategoryService(
        IExpenseCategoryRepository repository)
    {
        _repository = repository;
    }

    public async Task<ExpenseCategoryPagedResponse> GetAllAsync(
        string? search,
        bool? isActive,
        bool includeDeleted,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        search = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim();

        if (search?.Length > 150)
        {
            throw new ArgumentException(
                "Search cannot exceed 150 characters.");
        }

        var result = await _repository.GetAllAsync(
            search,
            isActive,
            includeDeleted,
            page,
            pageSize,
            cancellationToken);

        return new ExpenseCategoryPagedResponse
        {
            Items = result.Items,

            Page = page,

            PageSize = pageSize,

            TotalCount = result.TotalCount
        };
    }

    public Task<ExpenseCategoryResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        return _repository.GetByIdAsync(
            id,
            cancellationToken);
    }

    public Task<ExpenseCategoryResponse> CreateAsync(
        ExpenseCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedRequest = NormalizeRequest(request);

        return _repository.CreateAsync(
            normalizedRequest,
            cancellationToken);
    }

    public Task<ExpenseCategoryResponse?> UpdateAsync(
        Guid id,
        ExpenseCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        var normalizedRequest = NormalizeRequest(request);

        return _repository.UpdateAsync(
            id,
            normalizedRequest,
            cancellationToken);
    }

    public Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        return _repository.DeleteAsync(
            id,
            cancellationToken);
    }

    public Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id);

        return _repository.RestoreAsync(
            id,
            cancellationToken);
    }

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "Expense category ID cannot be empty.");
        }
    }

    private static ExpenseCategoryRequest NormalizeRequest(
        ExpenseCategoryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.CategoryName))
        {
            throw new ArgumentException(
                "Expense category name is required.");
        }

        var categoryName = request.CategoryName.Trim();

        if (categoryName.Length < 2 ||
            categoryName.Length > 150)
        {
            throw new ArgumentException(
                "Expense category name must contain " +
                "between 2 and 150 characters.");
        }

        return new ExpenseCategoryRequest
        {
            CategoryName = categoryName,

            IsActive = request.IsActive
        };
    }
}