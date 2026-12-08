using AutoGarage.Application.Features.Expenses;

namespace AutoGarage.Application.Interfaces.Services;

public interface IExpenseService
{
    Task<ExpensePagedResponse> GetAllAsync(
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
        ExpenseRequest request,
        CancellationToken cancellationToken = default);

    Task<ExpenseResponse?> UpdateAsync(
        Guid id,
        ExpenseRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}