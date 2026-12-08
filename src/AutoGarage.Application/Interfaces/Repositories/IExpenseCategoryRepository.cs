using AutoGarage.Application.Features.ExpenseCategories;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IExpenseCategoryRepository
{
    Task<(
        IReadOnlyList<ExpenseCategoryResponse> Items,
        int TotalCount)>
        GetAllAsync(
            string? search,
            bool? isActive,
            bool includeDeleted,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);

    Task<ExpenseCategoryResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ExpenseCategoryResponse> CreateAsync(
        ExpenseCategoryRequest request,
        CancellationToken cancellationToken = default);

    Task<ExpenseCategoryResponse?> UpdateAsync(
        Guid id,
        ExpenseCategoryRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}