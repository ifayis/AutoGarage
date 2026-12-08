using AutoGarage.Application.Features.Expenses;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class ExpenseRepository : IExpenseRepository
{
    private readonly AutoGarageDbContext _context;

    public ExpenseRepository(AutoGarageDbContext context)
    {
        _context = context;
    }

    private static IQueryable<ExpenseResponse> BuildQuery(
        IQueryable<Expense> query)
    {
        return query.Select(x => new ExpenseResponse
        {
            ExpenseId = x.ExpenseId,

            ExpenseCategoryId = x.ExpenseCategoryId,

            CategoryName = x.ExpenseCategory != null
                ? x.ExpenseCategory.CategoryName
                : string.Empty,

            ExpenseDate = x.ExpenseDate,

            Description = x.Description,

            CurrencyCode = x.CurrencyCode,

            Amount = x.Amount,

            VATRate = x.VATRate,

            VATAmount = x.VATAmount,

            RecoverableVATAmount = x.RecoverableVATAmount,

            TotalAmount = x.TotalAmount,

            PaymentMethod = x.PaymentMethod,

            ReferenceNumber = x.ReferenceNumber,

            Notes = x.Notes,

            IsDeleted = x.IsDeleted,

            CreatedAt = x.CreatedAt,

            UpdatedAt = x.UpdatedAt,

            DeletedAt = x.DeletedAt
        });
    }

    public async Task<(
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
            CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.Expenses
            .AsNoTracking()
            .Where(x => x.IsDeleted == includeDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();

            query = query.Where(x =>
                x.Description.ToUpper().Contains(term) ||

                (x.ExpenseCategory != null &&
                 x.ExpenseCategory.CategoryName
                    .ToUpper().Contains(term)) ||

                (x.ReferenceNumber != null &&
                 x.ReferenceNumber.ToUpper().Contains(term)) ||

                (x.Notes != null &&
                 x.Notes.ToUpper().Contains(term)));
        }

        if (expenseCategoryId.HasValue)
        {
            query = query.Where(x =>
                x.ExpenseCategoryId == expenseCategoryId.Value);
        }

        if (fromDate.HasValue)
        {
            var startDate = fromDate.Value.Date;

            query = query.Where(x =>
                x.ExpenseDate >= startDate);
        }

        if (toDate.HasValue)
        {
            var endDate = toDate.Value.Date.AddDays(1);

            query = query.Where(x =>
                x.ExpenseDate < endDate);
        }

        if (!string.IsNullOrWhiteSpace(paymentMethod))
        {
            query = query.Where(x =>
                x.PaymentMethod == paymentMethod);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var pagedQuery = query
            .OrderByDescending(x => x.ExpenseDate)
            .ThenByDescending(x => x.CreatedAt)
            .ThenBy(x => x.ExpenseId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize);

        var items = await BuildQuery(pagedQuery)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<ExpenseResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Expenses
            .AsNoTracking()
            .Where(x =>
                x.ExpenseId == id &&
                !x.IsDeleted);

        return await BuildQuery(query)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task ValidateCategoryAsync(
        Guid categoryId,
        bool requireActive,
        CancellationToken cancellationToken)
    {
        var category = await _context.ExpenseCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ExpenseCategoryId == categoryId,
                cancellationToken);

        if (category is null || category.IsDeleted)
        {
            throw new InvalidOperationException(
                "Expense category does not exist or is deleted.");
        }

        if (requireActive && !category.IsActive)
        {
            throw new InvalidOperationException(
                "Expense category is inactive.");
        }
    }

    public async Task<ExpenseResponse> CreateAsync(
        Expense expense,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        await ValidateCategoryAsync(
            expense.ExpenseCategoryId,
            true,
            cancellationToken);

        _context.Expenses.Add(expense);

        await _context.SaveChangesAsync(cancellationToken);

        var response = await GetByIdAsync(
            expense.ExpenseId,
            cancellationToken);

        if (response is null)
        {
            throw new InvalidOperationException(
                "Unable to retrieve the created expense.");
        }

        await transaction.CommitAsync(cancellationToken);

        return response;
    }

    public async Task<ExpenseResponse?> UpdateAsync(
        Guid id,
        Expense expense,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var existingExpense = await _context.Expenses
            .FirstOrDefaultAsync(
                x => x.ExpenseId == id &&
                     !x.IsDeleted,
                cancellationToken);

        if (existingExpense is null)
            return null;

        var categoryChanged =
            existingExpense.ExpenseCategoryId !=
            expense.ExpenseCategoryId;

        await ValidateCategoryAsync(
            expense.ExpenseCategoryId,
            categoryChanged,
            cancellationToken);

        existingExpense.ExpenseCategoryId =
            expense.ExpenseCategoryId;

        existingExpense.ExpenseDate =
            expense.ExpenseDate;

        existingExpense.Description =
            expense.Description;

        existingExpense.Amount =
            expense.Amount;

        existingExpense.VATRate =
            expense.VATRate;

        existingExpense.VATAmount =
            expense.VATAmount;

        existingExpense.RecoverableVATAmount =
            expense.RecoverableVATAmount;

        existingExpense.TotalAmount =
            expense.TotalAmount;

        existingExpense.PaymentMethod =
            expense.PaymentMethod;

        existingExpense.ReferenceNumber =
            expense.ReferenceNumber;

        existingExpense.Notes =
            expense.Notes;

        existingExpense.UpdatedAt =
            DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        var response = await GetByIdAsync(
            id,
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return response;
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var expense = await _context.Expenses
            .FirstOrDefaultAsync(
                x => x.ExpenseId == id &&
                     !x.IsDeleted,
                cancellationToken);

        if (expense is null)
            return false;

        var now = DateTime.UtcNow;

        expense.IsDeleted = true;

        expense.DeletedAt = now;

        expense.UpdatedAt = now;

        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    public async Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var expense = await _context.Expenses
            .FirstOrDefaultAsync(
                x => x.ExpenseId == id &&
                     x.IsDeleted,
                cancellationToken);

        if (expense is null)
            return false;

        await ValidateCategoryAsync(
            expense.ExpenseCategoryId,
            false,
            cancellationToken);

        expense.IsDeleted = false;

        expense.DeletedAt = null;

        expense.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return true;
    }
}