using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Features.Expenses;

public sealed class ExpenseService : IExpenseService
{
    private const decimal MaxMoney =
        999999999999999.999m;

    private readonly IExpenseRepository _repository;

    public ExpenseService(IExpenseRepository repository)
    {
        _repository = repository;
    }

    public async Task<ExpensePagedResponse> GetAllAsync(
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

        if (expenseCategoryId.HasValue)
        {
            ValidateId(
                expenseCategoryId.Value,
                "Expense category ID");
        }

        if (fromDate.HasValue &&
            toDate.HasValue &&
            fromDate.Value.Date > toDate.Value.Date)
        {
            throw new ArgumentException(
                "From date cannot be greater than to date.");
        }

        if (toDate.HasValue &&
            toDate.Value.Date == DateTime.MaxValue.Date)
        {
            throw new ArgumentException(
                "To date is outside the supported range.");
        }

        search = NormalizeOptionalText(
            search,
            250,
            "Search");

        if (!string.IsNullOrWhiteSpace(paymentMethod))
        {
            paymentMethod =
                PaymentMethods.Normalize(paymentMethod)
                ?? throw new ArgumentException(
                    "Invalid payment method.");
        }
        else
        {
            paymentMethod = null;
        }

        var result = await _repository.GetAllAsync(
            search,
            expenseCategoryId,
            fromDate,
            toDate,
            paymentMethod,
            includeDeleted,
            page,
            pageSize,
            cancellationToken);

        return new ExpensePagedResponse
        {
            Items = result.Items,

            Page = page,

            PageSize = pageSize,

            TotalCount = result.TotalCount
        };
    }

    public Task<ExpenseResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id, "Expense ID");

        return _repository.GetByIdAsync(
            id,
            cancellationToken);
    }

    public Task<ExpenseResponse> CreateAsync(
        ExpenseRequest request,
        CancellationToken cancellationToken = default)
    {
        var expense = BuildExpense(request);

        expense.ExpenseId = Guid.NewGuid();

        var now = DateTime.UtcNow;

        expense.CreatedAt = now;

        expense.UpdatedAt = now;

        expense.IsDeleted = false;

        return _repository.CreateAsync(
            expense,
            cancellationToken);
    }

    public Task<ExpenseResponse?> UpdateAsync(
        Guid id,
        ExpenseRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id, "Expense ID");

        var expense = BuildExpense(request);

        return _repository.UpdateAsync(
            id,
            expense,
            cancellationToken);
    }

    public Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id, "Expense ID");

        return _repository.DeleteAsync(
            id,
            cancellationToken);
    }

    public Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        ValidateId(id, "Expense ID");

        return _repository.RestoreAsync(
            id,
            cancellationToken);
    }

    private static Expense BuildExpense(
        ExpenseRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateId(
            request.ExpenseCategoryId,
            "Expense category ID");

        if (request.ExpenseDate == default)
        {
            throw new ArgumentException(
                "Expense date is required.");
        }

        // Oman business date (UTC+04:00).
        var omanToday = DateTimeOffset.UtcNow
            .ToOffset(TimeSpan.FromHours(4))
            .Date;

        if (request.ExpenseDate.Date > omanToday)
        {
            throw new ArgumentException(
                "Expense date cannot be in the future.");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            throw new ArgumentException(
                "Expense description is required.");
        }

        var description = request.Description.Trim();

        if (description.Length < 2 ||
            description.Length > 250)
        {
            throw new ArgumentException(
                "Description must contain between " +
                "2 and 250 characters.");
        }

        if (request.Amount <= 0 ||
            request.Amount > MaxMoney)
        {
            throw new ArgumentException(
                "Expense amount must be greater than zero " +
                "and within the supported range.");
        }

        if (request.Amount != RoundMoney(request.Amount))
        {
            throw new ArgumentException(
                "Expense amount supports a maximum " +
                "of three decimal places.");
        }

        if (request.VATRate < 0 ||
            request.VATRate > 100)
        {
            throw new ArgumentException(
                "VAT rate must be between 0 and 100.");
        }

        if (request.VATRate !=
            Math.Round(request.VATRate, 2))
        {
            throw new ArgumentException(
                "VAT rate supports a maximum " +
                "of two decimal places.");
        }

        var amount = RoundMoney(request.Amount);

        var vatRate = request.VATRate;

        var vatAmount = RoundMoney(
            amount * vatRate / 100m);

        var recoverableVAT =
            request.RecoverableVATAmount;

        if (recoverableVAT < 0 ||
            recoverableVAT > vatAmount)
        {
            throw new ArgumentException(
                "Recoverable VAT must be between " +
                "zero and the calculated VAT amount.");
        }

        if (recoverableVAT != RoundMoney(recoverableVAT))
        {
            throw new ArgumentException(
                "Recoverable VAT supports a maximum " +
                "of three decimal places.");
        }

        var totalAmount = RoundMoney(
            amount + vatAmount);

        if (totalAmount > MaxMoney)
        {
            throw new ArgumentException(
                "Total expense amount exceeds " +
                "the supported monetary range.");
        }

        var paymentMethod =
            PaymentMethods.Normalize(request.PaymentMethod)
            ?? throw new ArgumentException(
                "Payment method must be Cash, Card, " +
                "Bank Transfer or Other.");

        var referenceNumber = NormalizeOptionalText(
            request.ReferenceNumber,
            150,
            "Reference number");

        var notes = NormalizeOptionalText(
            request.Notes,
            1000,
            "Notes");

        return new Expense
        {
            ExpenseCategoryId = request.ExpenseCategoryId,

            ExpenseDate = request.ExpenseDate.Date,

            Description = description,

            CurrencyCode = "OMR",

            Amount = amount,

            VATRate = vatRate,

            VATAmount = vatAmount,

            RecoverableVATAmount = recoverableVAT,

            TotalAmount = totalAmount,

            PaymentMethod = paymentMethod,

            ReferenceNumber = referenceNumber,

            Notes = notes
        };
    }

    private static void ValidateId(
        Guid id,
        string fieldName)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                $"{fieldName} cannot be empty.");
        }
    }

    private static string? NormalizeOptionalText(
        string? value,
        int maxLength,
        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Trim();

        if (value.Length > maxLength)
        {
            throw new ArgumentException(
                $"{fieldName} cannot exceed " +
                $"{maxLength} characters.");
        }

        return value;
    }

    private static decimal RoundMoney(decimal value)
    {
        return Math.Round(
            value,
            3,
            MidpointRounding.AwayFromZero);
    }
}