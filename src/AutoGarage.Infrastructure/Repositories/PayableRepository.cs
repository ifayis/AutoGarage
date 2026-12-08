using AutoGarage.Application.Features.Payables;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class PayableRepository : IPayableRepository
{
    private readonly AutoGarageDbContext _context;

    public PayableRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    private sealed class PurchaseRow
    {
        public Guid PurchaseId { get; set; }

        public Guid SupplierId { get; set; }

        public DateTime PurchaseDate { get; set; }

        public decimal GrandTotal { get; set; }

        public decimal AmountPaid { get; set; }

        public decimal BalanceDue { get; set; }

        public DateTime? LastPaymentDate { get; set; }
    }

    private IQueryable<PurchaseRow> BuildPurchaseQuery()
    {
        var payments = _context.PurchasePayments
            .AsNoTracking()
            .GroupBy(x => x.PurchaseId)
            .Select(g => new
            {
                PurchaseId = g.Key,

                AmountPaid = g.Sum(x => x.Amount),

                LastPaymentDate =
                    g.Max(x => (DateTime?)x.PaidAt)
            });

        var query =
            from purchase in _context.Purchases.AsNoTracking()

            where !purchase.IsDeleted
                && purchase.Status == "Received"

            join payment in payments
                on purchase.PurchaseId equals payment.PurchaseId
                into paymentGroup

            from payment in paymentGroup.DefaultIfEmpty()

            select new PurchaseRow
            {
                PurchaseId = purchase.PurchaseId,

                SupplierId = purchase.SupplierId,

                PurchaseDate = purchase.PurchaseDate,

                GrandTotal = purchase.GrandTotal,

                AmountPaid =
                    (decimal?)payment.AmountPaid ?? 0m,

                BalanceDue =
                    purchase.GrandTotal -
                    ((decimal?)payment.AmountPaid ?? 0m),

                LastPaymentDate =
                    payment.LastPaymentDate
            };

        return query;
    }

    private IQueryable<SupplierPayableResponse>
        BuildSupplierQuery()
    {
        var balances = BuildPurchaseQuery()
            .GroupBy(x => x.SupplierId)
            .Select(g => new
            {
                SupplierId = g.Key,

                TotalPurchases = g.Count(),

                UnpaidPurchases = g.Count(x =>
                    x.AmountPaid == 0m &&
                    x.BalanceDue > 0m),

                PartiallyPaidPurchases = g.Count(x =>
                    x.AmountPaid > 0m &&
                    x.BalanceDue > 0m),

                PaidPurchases = g.Count(x =>
                    x.BalanceDue <= 0m),

                TotalPurchaseAmount =
                    g.Sum(x => x.GrandTotal),

                TotalPaid =
                    g.Sum(x => x.AmountPaid),

                OutstandingBalance =
                    g.Sum(x =>
                        x.BalanceDue > 0m
                            ? x.BalanceDue
                            : 0m),

                LastPurchaseDate =
                    g.Max(x => (DateTime?)x.PurchaseDate),

                LastPaymentDate =
                    g.Max(x => x.LastPaymentDate),

                OldestOutstandingPurchaseDate =
                    g.Min(x =>
                        x.BalanceDue > 0m
                            ? (DateTime?)x.PurchaseDate
                            : null)
            });

        var query =
            from supplier in _context.Suppliers
                .AsNoTracking()

            join balance in balances
                on supplier.SupplierId
                equals balance.SupplierId
                into balanceGroup

            from balance in balanceGroup.DefaultIfEmpty()

            select new SupplierPayableResponse
            {
                SupplierId = supplier.SupplierId,

                CompanyName = supplier.CompanyName,

                ContactPerson = supplier.ContactPerson,

                Mobile = supplier.Mobile,

                Email = supplier.Email,

                IsActive = supplier.IsActive,

                IsDeleted = supplier.IsDeleted,

                CurrencyCode = "OMR",

                TotalPurchases =
                    (int?)balance.TotalPurchases ?? 0,

                UnpaidPurchases =
                    (int?)balance.UnpaidPurchases ?? 0,

                PartiallyPaidPurchases =
                    (int?)balance.PartiallyPaidPurchases ?? 0,

                PaidPurchases =
                    (int?)balance.PaidPurchases ?? 0,

                TotalPurchaseAmount =
                    (decimal?)balance.TotalPurchaseAmount ?? 0m,

                TotalPaid =
                    (decimal?)balance.TotalPaid ?? 0m,

                OutstandingBalance =
                    (decimal?)balance.OutstandingBalance ?? 0m,

                LastPurchaseDate =
                    balance.LastPurchaseDate,

                LastPaymentDate =
                    balance.LastPaymentDate,

                OldestOutstandingPurchaseDate =
                    balance.OldestOutstandingPurchaseDate
            };

        return query;
    }

    public async Task<PayableSummaryResponse>
        GetSummaryAsync(
            CancellationToken cancellationToken = default)
    {
        var purchases = BuildPurchaseQuery();

        var summary = await purchases
            .GroupBy(x => 1)
            .Select(g => new PayableSummaryResponse
            {
                CurrencyCode = "OMR",

                TotalPurchases = g.Count(),

                UnpaidPurchases = g.Count(x =>
                    x.AmountPaid == 0m &&
                    x.BalanceDue > 0m),

                PartiallyPaidPurchases = g.Count(x =>
                    x.AmountPaid > 0m &&
                    x.BalanceDue > 0m),

                PaidPurchases = g.Count(x =>
                    x.BalanceDue <= 0m),

                TotalPurchaseAmount =
                    g.Sum(x => x.GrandTotal),

                TotalPaid =
                    g.Sum(x => x.AmountPaid),

                OutstandingBalance =
                    g.Sum(x =>
                        x.BalanceDue > 0m
                            ? x.BalanceDue
                            : 0m)
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? new PayableSummaryResponse();

        summary.TotalSuppliers = await _context.Suppliers
            .AsNoTracking()
            .CountAsync(
                x => !x.IsDeleted,
                cancellationToken);

        summary.SuppliersWithOutstanding = await purchases
            .Where(x => x.BalanceDue > 0m)
            .Select(x => x.SupplierId)
            .Distinct()
            .CountAsync(cancellationToken);

        return summary;
    }

    public async Task<
        PayablePagedResponse<SupplierPayableResponse>>
        GetAllAsync(
            string? search,
            bool outstandingOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var query = BuildSupplierQuery();

        query = query.Where(x =>
            !x.IsDeleted || x.TotalPurchases > 0);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.CompanyName.Contains(term) ||

                (x.ContactPerson != null &&
                 x.ContactPerson.Contains(term)) ||

                (x.Mobile != null &&
                 x.Mobile.Contains(term)) ||

                (x.Email != null &&
                 x.Email.Contains(term)));
        }

        if (outstandingOnly)
        {
            query = query.Where(x =>
                x.OutstandingBalance > 0m);
        }

        var totalCount = await query
            .CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.OutstandingBalance)
            .ThenBy(x => x.CompanyName)
            .ThenBy(x => x.SupplierId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PayablePagedResponse<
            SupplierPayableResponse>
        {
            Items = items,

            Page = page,

            PageSize = pageSize,

            TotalCount = totalCount
        };
    }

    public async Task<SupplierPayableResponse?>
        GetBySupplierIdAsync(
            Guid supplierId,
            CancellationToken cancellationToken = default)
    {
        return await BuildSupplierQuery()
            .FirstOrDefaultAsync(
                x => x.SupplierId == supplierId,
                cancellationToken);
    }

    public async Task<
        PayablePagedResponse<PayablePurchaseResponse>?>
        GetPurchasesAsync(
            Guid supplierId,
            string? paymentStatus,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var supplierExists = await _context.Suppliers
            .AsNoTracking()
            .AnyAsync(
                x => x.SupplierId == supplierId,
                cancellationToken);

        if (!supplierExists)
            return null;

        var query = BuildPurchaseQuery()
            .Where(x => x.SupplierId == supplierId);

        query = paymentStatus switch
        {
            PaymentStatuses.Unpaid =>
                query.Where(x =>
                    x.AmountPaid == 0m &&
                    x.BalanceDue > 0m),

            PaymentStatuses.PartiallyPaid =>
                query.Where(x =>
                    x.AmountPaid > 0m &&
                    x.BalanceDue > 0m),

            PaymentStatuses.Paid =>
                query.Where(x =>
                    x.BalanceDue <= 0m),

            _ => query
        };

        return await LoadPurchasePageAsync(
            query,
            page,
            pageSize,
            cancellationToken);
    }

    private async Task<
        PayablePagedResponse<PayablePurchaseResponse>>
        LoadPurchasePageAsync(
            IQueryable<PurchaseRow> query,
            int page,
            int pageSize,
            CancellationToken cancellationToken)
    {
        var totalCount = await query
            .CountAsync(cancellationToken);

        var purchaseIds = await query
            .OrderByDescending(x => x.PurchaseDate)
            .ThenByDescending(x => x.PurchaseId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => x.PurchaseId)
            .ToListAsync(cancellationToken);

        if (purchaseIds.Count == 0)
        {
            return new PayablePagedResponse<
                PayablePurchaseResponse>
            {
                Page = page,

                PageSize = pageSize,

                TotalCount = totalCount
            };
        }

        var purchases = await _context.Purchases
            .AsNoTracking()
            .Where(x =>
                purchaseIds.Contains(x.PurchaseId) &&
                !x.IsDeleted &&
                x.Status == "Received")
            .Include(x => x.Payments)
            .ToListAsync(cancellationToken);

        var purchaseOrder = purchaseIds
            .Select((id, index) => new
            {
                Id = id,
                Index = index
            })
            .ToDictionary(x => x.Id, x => x.Index);

        var items = purchases
            .OrderBy(x => purchaseOrder[x.PurchaseId])
            .Select(MapPurchase)
            .ToList();

        return new PayablePagedResponse<
            PayablePurchaseResponse>
        {
            Items = items,

            Page = page,

            PageSize = pageSize,

            TotalCount = totalCount
        };
    }

    private static PayablePurchaseResponse MapPurchase(
        Purchase purchase)
    {
        return new PayablePurchaseResponse
        {
            PurchaseId = purchase.PurchaseId,

            SupplierId = purchase.SupplierId,

            PurchaseNumber = purchase.PurchaseNumber,

            PurchaseDate = purchase.PurchaseDate,

            CurrencyCode = purchase.CurrencyCode,

            SubTotal = purchase.SubTotal,

            DiscountAmount = purchase.DiscountAmount,

            VATAmount = purchase.VATAmount,

            GrandTotal = purchase.GrandTotal,

            Status = purchase.Status,

            Notes = purchase.Notes,

            Payments = purchase.Payments
                .OrderByDescending(x => x.PaidAt)
                .ThenByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.PurchasePaymentId)
                .Select(x => new PayablePaymentResponse
                {
                    PurchasePaymentId = x.PurchasePaymentId,

                    PurchaseId = x.PurchaseId,

                    Amount = x.Amount,

                    PaymentMethod = x.PaymentMethod,

                    PaymentReference = x.PaymentReference,

                    PaidAt = DateTime.SpecifyKind(
                        x.PaidAt,
                        DateTimeKind.Utc),

                    Notes = x.Notes,

                    CreatedAt = DateTime.SpecifyKind(
                        x.CreatedAt,
                        DateTimeKind.Utc)
                })
                .ToList()
        };
    }
}