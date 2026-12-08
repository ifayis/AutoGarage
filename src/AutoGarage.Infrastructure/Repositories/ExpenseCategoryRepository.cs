using AutoGarage.Application.Features.ExpenseCategories;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class ExpenseCategoryRepository
    : IExpenseCategoryRepository
{
    private readonly AutoGarageDbContext _context;

    public ExpenseCategoryRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    private IQueryable<ExpenseCategoryResponse> BuildQuery(
        IQueryable<ExpenseCategory> query)
    {
        return query.Select(x => new ExpenseCategoryResponse
        {
            ExpenseCategoryId = x.ExpenseCategoryId,

            CategoryName = x.CategoryName,

            TotalExpenses = x.Expenses.Count(
                expense => !expense.IsDeleted),

            IsActive = x.IsActive,

            IsDeleted = x.IsDeleted,

            CreatedAt = x.CreatedAt,

            UpdatedAt = x.UpdatedAt,

            DeletedAt = x.DeletedAt
        });
    }

    public async Task<(
        IReadOnlyList<ExpenseCategoryResponse> Items,
        int TotalCount)>
        GetAllAsync(
            string? search,
            bool? isActive,
            bool includeDeleted,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.ExpenseCategories
            .AsNoTracking()
            .Where(x => x.IsDeleted == includeDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();

            query = query.Where(x =>
                x.CategoryName.ToUpper().Contains(term));
        }

        if (isActive.HasValue)
        {
            query = query.Where(x =>
                x.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var pagedQuery = query
            .OrderBy(x => x.CategoryName)
            .ThenBy(x => x.ExpenseCategoryId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize);

        var items = await BuildQuery(pagedQuery)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<ExpenseCategoryResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var query = _context.ExpenseCategories
            .AsNoTracking()
            .Where(x =>
                x.ExpenseCategoryId == id &&
                !x.IsDeleted);

        return await BuildQuery(query)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<bool> NameExistsAsync(
        string categoryName,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        var normalizedName =
            categoryName.Trim().ToUpperInvariant();

        var query = _context.ExpenseCategories
            .AsNoTracking()
            .Where(x =>
                x.CategoryName.ToUpper() == normalizedName);

        if (excludedId.HasValue)
        {
            query = query.Where(x =>
                x.ExpenseCategoryId != excludedId.Value);
        }

        return await query.AnyAsync(cancellationToken);
    }

    public async Task<ExpenseCategoryResponse> CreateAsync(
        ExpenseCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var categoryName = request.CategoryName.Trim();

        if (await NameExistsAsync(
                categoryName,
                null,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "An expense category with this name already exists.");
        }

        var now = DateTime.UtcNow;

        var category = new ExpenseCategory
        {
            ExpenseCategoryId = Guid.NewGuid(),

            CategoryName = categoryName,

            IsActive = request.IsActive,

            IsDeleted = false,

            CreatedAt = now,

            UpdatedAt = now,

            DeletedAt = null
        };

        _context.ExpenseCategories.Add(category);

        await _context.SaveChangesAsync(cancellationToken);

        var response = new ExpenseCategoryResponse
        {
            ExpenseCategoryId = category.ExpenseCategoryId,

            CategoryName = category.CategoryName,

            TotalExpenses = 0,

            IsActive = category.IsActive,

            IsDeleted = category.IsDeleted,

            CreatedAt = category.CreatedAt,

            UpdatedAt = category.UpdatedAt,

            DeletedAt = category.DeletedAt
        };

        await transaction.CommitAsync(cancellationToken);

        return response;
    }

    public async Task<ExpenseCategoryResponse?> UpdateAsync(
        Guid id,
        ExpenseCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var category = await _context.ExpenseCategories
            .FirstOrDefaultAsync(
                x => x.ExpenseCategoryId == id &&
                     !x.IsDeleted,
                cancellationToken);

        if (category is null)
            return null;

        var categoryName = request.CategoryName.Trim();

        if (await NameExistsAsync(
                categoryName,
                id,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "An expense category with this name already exists.");
        }

        category.CategoryName = categoryName;

        category.IsActive = request.IsActive;

        category.UpdatedAt = DateTime.UtcNow;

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

        var category = await _context.ExpenseCategories
            .FirstOrDefaultAsync(
                x => x.ExpenseCategoryId == id &&
                     !x.IsDeleted,
                cancellationToken);

        if (category is null)
            return false;

        var hasExpenses = await _context.Expenses
            .AnyAsync(
                x => x.ExpenseCategoryId == id &&
                     !x.IsDeleted,
                cancellationToken);

        if (hasExpenses)
        {
            throw new InvalidOperationException(
                "This expense category is associated with " +
                "existing expenses and cannot be deleted. " +
                "Deactivate the category instead.");
        }

        var now = DateTime.UtcNow;

        category.IsDeleted = true;

        category.IsActive = false;

        category.DeletedAt = now;

        category.UpdatedAt = now;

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

        var category = await _context.ExpenseCategories
            .FirstOrDefaultAsync(
                x => x.ExpenseCategoryId == id &&
                     x.IsDeleted,
                cancellationToken);

        if (category is null)
            return false;

        if (await NameExistsAsync(
                category.CategoryName,
                id,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Another expense category with this name " +
                "already exists.");
        }

        category.IsDeleted = false;

        category.IsActive = true;

        category.DeletedAt = null;

        category.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return true;
    }
}