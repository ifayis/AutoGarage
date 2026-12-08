using System.Data;
using System.Globalization;
using AutoGarage.Application.Features.Finance;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class FinanceRepository : IFinanceRepository
{
    private readonly AutoGarageDbContext _db;

    public FinanceRepository(AutoGarageDbContext db)
    {
        _db = db;
    }

    // =====================================================
    // SUMMARY
    // =====================================================

    public Task<FinanceSummaryResponse> GetSummaryAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            var profitLoss = await BuildProfitLossAsync(
                fromDate, toDate, cancellationToken);

            var cashFlow = await BuildCashFlowAsync(
                fromDate, toDate, cancellationToken);

            var vat = await BuildVatSummaryAsync(
                fromDate,
                toDate,
                profitLoss,
                cancellationToken);

            var position = await BuildFinancialPositionAsync(
                cancellationToken);

            return new FinanceSummaryResponse
            {
                FromDate = fromDate,
                ToDate = toDate,
                GeneratedAtUtc = DateTime.UtcNow,
                ProfitLoss = profitLoss,
                CashFlow = cashFlow,
                VAT = vat,
                CurrentFinancialPosition = position
            };
        }, cancellationToken);
    }

    // =====================================================
    // PROFIT AND LOSS
    // =====================================================

    public Task<ProfitLossResponse> GetProfitLossAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(
            () => BuildProfitLossAsync(
                fromDate, toDate, cancellationToken),
            cancellationToken);
    }

    private async Task<ProfitLossResponse> BuildProfitLossAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken)
    {
        var (start, end) = GetBounds(fromDate, toDate);

        var sales = await ActiveSales()
            .Where(x =>
                x.SaleDate >= start &&
                x.SaleDate < end)
            .GroupBy(x => 1)
            .Select(g => new
            {
                Count = g.Count(),

                SubTotal = g.Sum(x => x.SubTotal),

                Discount = g.Sum(x => x.DiscountAmount),

                Labour = g.Sum(x => x.LabourCharge),

                VAT = g.Sum(x => x.VATAmount),

                GrandTotal = g.Sum(x => x.GrandTotal),

                COGS = g.Sum(x => x.CostOfGoodsSold)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var expenses = await ActiveExpenses()
            .Where(x =>
                x.ExpenseDate >= start &&
                x.ExpenseDate < end)
            .GroupBy(x => 1)
            .Select(g => new
            {
                Amount = g.Sum(x => x.Amount),

                VAT = g.Sum(x => x.VATAmount),

                RecoverableVAT =
                    g.Sum(x => x.RecoverableVATAmount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new ProfitLossResponse
        {
            FromDate = fromDate,

            ToDate = toDate,

            TotalSales = sales?.Count ?? 0,

            SalesSubTotal = sales?.SubTotal ?? 0m,

            SalesDiscountAmount = sales?.Discount ?? 0m,

            LabourCharges = sales?.Labour ?? 0m,

            SalesVATAmount = sales?.VAT ?? 0m,

            TotalSalesIncludingVAT =
                sales?.GrandTotal ?? 0m,

            CostOfGoodsSold = sales?.COGS ?? 0m,

            ExpenseAmount = expenses?.Amount ?? 0m,

            ExpenseVATAmount = expenses?.VAT ?? 0m,

            RecoverableExpenseVAT =
                expenses?.RecoverableVAT ?? 0m
        };
    }

    // =====================================================
    // PROFIT TREND
    // =====================================================

    public Task<ProfitTrendResponse> GetProfitTrendAsync(
        DateOnly fromDate,
        DateOnly toDate,
        string groupBy,
        CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(
            () => BuildProfitTrendAsync(
                fromDate,
                toDate,
                groupBy,
                cancellationToken),
            cancellationToken);
    }

    private async Task<ProfitTrendResponse> BuildProfitTrendAsync(
        DateOnly fromDate,
        DateOnly toDate,
        string groupBy,
        CancellationToken cancellationToken)
    {
        var (start, end) = GetBounds(fromDate, toDate);

        var monthly = groupBy == "Monthly";

        var sales = await ActiveSales()
            .Where(x =>
                x.SaleDate >= start &&
                x.SaleDate < end)
            .GroupBy(x => new
            {
                Year = x.SaleDate.Year,

                Month = x.SaleDate.Month,

                Day = monthly ? 1 : x.SaleDate.Day
            })
            .Select(g => new
            {
                g.Key.Year,

                g.Key.Month,

                g.Key.Day,

                Count = g.Count(),

                Revenue = g.Sum(x =>
                    x.SubTotal
                    - x.DiscountAmount
                    + x.LabourCharge),

                COGS = g.Sum(x => x.CostOfGoodsSold)
            })
            .ToListAsync(cancellationToken);

        var expenses = await ActiveExpenses()
            .Where(x =>
                x.ExpenseDate >= start &&
                x.ExpenseDate < end)
            .GroupBy(x => new
            {
                Year = x.ExpenseDate.Year,

                Month = x.ExpenseDate.Month,

                Day = monthly ? 1 : x.ExpenseDate.Day
            })
            .Select(g => new
            {
                g.Key.Year,

                g.Key.Month,

                g.Key.Day,

                OperatingExpenses = g.Sum(x =>
                    x.Amount
                    + x.VATAmount
                    - x.RecoverableVATAmount)
            })
            .ToListAsync(cancellationToken);

        var salesLookup = sales.ToDictionary(
            x => new DateOnly(x.Year, x.Month, x.Day));

        var expenseLookup = expenses.ToDictionary(
            x => new DateOnly(x.Year, x.Month, x.Day));

        var response = new ProfitTrendResponse
        {
            FromDate = fromDate,
            ToDate = toDate,
            GroupBy = groupBy
        };

        var cursor = monthly
            ? new DateOnly(fromDate.Year, fromDate.Month, 1)
            : fromDate;

        while (cursor <= toDate)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var next = monthly
                ? cursor.AddMonths(1)
                : cursor.AddDays(1);

            var periodStart = cursor < fromDate
                ? fromDate
                : cursor;

            var periodEnd = next.AddDays(-1);

            if (periodEnd > toDate)
                periodEnd = toDate;

            salesLookup.TryGetValue(
                cursor, out var sale);

            expenseLookup.TryGetValue(
                cursor, out var expense);

            response.Items.Add(
                new ProfitTrendItemResponse
                {
                    PeriodStart = periodStart,

                    PeriodEnd = periodEnd,

                    Label = monthly
                        ? cursor.ToString(
                            "yyyy-MM",
                            CultureInfo.InvariantCulture)
                        : cursor.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),

                    TotalSales = sale?.Count ?? 0,

                    NetSalesRevenue =
                        sale?.Revenue ?? 0m,

                    CostOfGoodsSold =
                        sale?.COGS ?? 0m,

                    OperatingExpenses =
                        expense?.OperatingExpenses ?? 0m
                });

            cursor = next;
        }

        return response;
    }

    // =====================================================
    // CASH FLOW
    // =====================================================

    public Task<CashFlowResponse> GetCashFlowAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(
            () => BuildCashFlowAsync(
                fromDate, toDate, cancellationToken),
            cancellationToken);
    }

    private async Task<CashFlowResponse> BuildCashFlowAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken)
    {
        var (start, end) = GetBounds(fromDate, toDate);

        var customerPayments = await _db.SalePayments
            .AsNoTracking()
            .Where(x =>
                x.Sale != null &&
                !x.Sale.IsDeleted &&
                x.Sale.Status == "Completed" &&
                x.PaidAt >= start &&
                x.PaidAt < end)
            .GroupBy(x => x.PaymentMethod)
            .Select(g => new
            {
                Method = g.Key,

                Amount = g.Sum(x => x.Amount)
            })
            .ToListAsync(cancellationToken);

        var supplierPayments = await _db.PurchasePayments
            .AsNoTracking()
            .Where(x =>
                x.Purchase != null &&
                !x.Purchase.IsDeleted &&
                x.Purchase.Status == "Received" &&
                x.PaidAt >= start &&
                x.PaidAt < end)
            .GroupBy(x => x.PaymentMethod)
            .Select(g => new
            {
                Method = g.Key,

                Amount = g.Sum(x => x.Amount)
            })
            .ToListAsync(cancellationToken);

        var expensePayments = await ActiveExpenses()
            .Where(x =>
                x.ExpenseDate >= start &&
                x.ExpenseDate < end)
            .GroupBy(x => x.PaymentMethod)
            .Select(g => new
            {
                Method = g.Key,

                Amount = g.Sum(x => x.TotalAmount)
            })
            .ToListAsync(cancellationToken);

        var methods = new[]
        {
            "Cash",
            "Card",
            "Bank Transfer",
            "Other"
        };

        var breakdown = methods.ToDictionary(
            method => method,
            method => new PaymentMethodSummaryResponse
            {
                PaymentMethod = method
            });

        foreach (var payment in customerPayments)
        {
            var method = NormalizePaymentMethod(
                payment.Method);

            breakdown[method].CustomerPayments +=
                payment.Amount;
        }

        foreach (var payment in supplierPayments)
        {
            var method = NormalizePaymentMethod(
                payment.Method);

            breakdown[method].SupplierPayments +=
                payment.Amount;
        }

        foreach (var payment in expensePayments)
        {
            var method = NormalizePaymentMethod(
                payment.Method);

            breakdown[method].ExpensePayments +=
                payment.Amount;
        }

        return new CashFlowResponse
        {
            FromDate = fromDate,

            ToDate = toDate,

            PaymentMethods = methods
                .Select(x => breakdown[x])
                .ToList()
        };
    }

    // =====================================================
    // VAT SUMMARY
    // =====================================================

    public Task<VatSummaryResponse> GetVatSummaryAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            var profitLoss = await BuildProfitLossAsync(
                fromDate,
                toDate,
                cancellationToken);

            return await BuildVatSummaryAsync(
                fromDate,
                toDate,
                profitLoss,
                cancellationToken);
        }, cancellationToken);
    }

    private async Task<VatSummaryResponse> BuildVatSummaryAsync(
        DateOnly fromDate,
        DateOnly toDate,
        ProfitLossResponse profitLoss,
        CancellationToken cancellationToken)
    {
        var (start, end) = GetBounds(fromDate, toDate);

        var purchaseVAT = await ActivePurchases()
            .Where(x =>
                x.PurchaseDate >= start &&
                x.PurchaseDate < end)
            .SumAsync(
                x => (decimal?)x.VATAmount,
                cancellationToken) ?? 0m;

        return new VatSummaryResponse
        {
            FromDate = fromDate,

            ToDate = toDate,

            OutputVAT = profitLoss.SalesVATAmount,

            PurchaseVAT = purchaseVAT,

            ExpenseVAT = profitLoss.ExpenseVATAmount,

            RecoverableExpenseVAT =
                profitLoss.RecoverableExpenseVAT
        };
    }

    // =====================================================
    // CURRENT FINANCIAL POSITION
    // =====================================================

    public Task<FinancialPositionResponse>
        GetFinancialPositionAsync(
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(
            () => BuildFinancialPositionAsync(
                cancellationToken),
            cancellationToken);
    }

    private async Task<FinancialPositionResponse>
        BuildFinancialPositionAsync(
            CancellationToken cancellationToken)
    {
        // Aggregate customer payments separately to avoid
        // SQL Server SUM over a correlated subquery.

        var salePaymentTotals = _db.SalePayments
            .AsNoTracking()
            .GroupBy(x => x.SaleId)
            .Select(g => new
            {
                SaleId = g.Key,

                AmountPaid = g.Sum(x => x.Amount)
            });

        var saleBalances =
            from sale in ActiveSales()

            join payment in salePaymentTotals
                on sale.SaleId equals payment.SaleId
                into paymentGroup

            from payment in paymentGroup.DefaultIfEmpty()

            select new
            {
                sale.CustomerId,

                Balance = sale.GrandTotal
                    - ((decimal?)payment.AmountPaid ?? 0m)
            };

        var receivables = await saleBalances
            .Where(x => x.Balance > 0m)
            .GroupBy(x => x.CustomerId.HasValue)
            .Select(g => new
            {
                HasCustomer = g.Key,

                Count = g.Count(),

                Balance = g.Sum(x => x.Balance)
            })
            .ToListAsync(cancellationToken);

        // Supplier payment totals.

        var purchasePaymentTotals = _db.PurchasePayments
            .AsNoTracking()
            .GroupBy(x => x.PurchaseId)
            .Select(g => new
            {
                PurchaseId = g.Key,

                AmountPaid = g.Sum(x => x.Amount)
            });

        var purchaseBalances =
            from purchase in ActivePurchases()

            join payment in purchasePaymentTotals
                on purchase.PurchaseId
                equals payment.PurchaseId
                into paymentGroup

            from payment in paymentGroup.DefaultIfEmpty()

            select new
            {
                Balance = purchase.GrandTotal
                    - ((decimal?)payment.AmountPaid ?? 0m)
            };

        var payables = await purchaseBalances
            .Where(x => x.Balance > 0m)
            .GroupBy(x => 1)
            .Select(g => new
            {
                Count = g.Count(),

                Balance = g.Sum(x => x.Balance)
            })
            .FirstOrDefaultAsync(cancellationToken);

        // Inventory valuation using remaining FIFO lots.

        var availableLots = _db.InventoryLots
            .AsNoTracking()
            .Where(x => x.RemainingQuantity > 0);

        var inventory = await availableLots
            .GroupBy(x => 1)
            .Select(g => new
            {
                Quantity = g.Sum(
                    x => (long)x.RemainingQuantity),

                Value = g.Sum(
                    x => x.RemainingQuantity * x.UnitCost)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var productsInStock = await availableLots
            .Select(x => x.ProductId)
            .Distinct()
            .CountAsync(cancellationToken);

        return new FinancialPositionResponse
        {
            GeneratedAtUtc = DateTime.UtcNow,

            CustomerReceivables = receivables
                .Where(x => x.HasCustomer)
                .Sum(x => x.Balance),

            UnassignedReceivables = receivables
                .Where(x => !x.HasCustomer)
                .Sum(x => x.Balance),

            OutstandingSalesCount =
                receivables.Sum(x => x.Count),

            TotalPayables = payables?.Balance ?? 0m,

            OutstandingPurchasesCount =
                payables?.Count ?? 0,

            InventoryQuantity =
                inventory?.Quantity ?? 0L,

            InventoryValue =
                inventory?.Value ?? 0m,

            ProductsInStock = productsInStock
        };
    }

    // =====================================================
    // QUERY HELPERS
    // =====================================================

    private IQueryable<Sale> ActiveSales()
    {
        return _db.Sales
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Completed");
    }

    private IQueryable<Purchase> ActivePurchases()
    {
        return _db.Purchases
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Received");
    }

    private IQueryable<Expense> ActiveExpenses()
    {
        return _db.Expenses
            .AsNoTracking()
            .Where(x => !x.IsDeleted);
    }

    private static (DateTime Start, DateTime End) GetBounds(
        DateOnly fromDate,
        DateOnly toDate)
    {
        return (
            fromDate.ToDateTime(TimeOnly.MinValue),

            toDate.AddDays(1)
                .ToDateTime(TimeOnly.MinValue)
        );
    }

    private static string NormalizePaymentMethod(
        string? method)
    {
        return method?.Trim().ToUpperInvariant() switch
        {
            "CASH" => "Cash",

            "CARD" => "Card",

            "BANK TRANSFER" => "Bank Transfer",

            "OTHER" => "Other",

            _ => "Other"
        };
    }

    private async Task<T> ReadConsistentlyAsync<T>(
        Func<Task<T>> action,
        CancellationToken cancellationToken)
    {
        if (_db.Database.CurrentTransaction != null)
        {
            return await action();
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var result = await action();

            await transaction.CommitAsync(
                cancellationToken);

            return result;
        });
    }
}