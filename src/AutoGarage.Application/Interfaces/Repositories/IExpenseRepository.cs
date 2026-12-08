using AutoGarage.Application.Features.Expenses;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IExpenseRepository
{
    Task<(
        IReadOnlyList<ExpenseResponse> Items,
        int TotalCount)>
        GetAllAsync(
            string? search,
            Guid? expenseCategoryId,
            DateTime? fromDate,
            DateTime? toDate,
            string? paymentMethod,
            bool includeDeleted,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);

    Task<ExpenseResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ExpenseResponse> CreateAsync(
        Expense expense,
        CancellationToken cancellationToken = default);

    Task<ExpenseResponse?> UpdateAsync(
        Guid id,
        Expense expense,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}