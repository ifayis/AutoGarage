using AutoGarage.Application.Features.Receivables;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class ReceivableRepository : IReceivableRepository
{
    private readonly AutoGarageDbContext _context;

    public ReceivableRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    private sealed class InvoiceRow
    {
        public Guid SaleId { get; set; }

        public Guid? CustomerId { get; set; }

        public DateTime SaleDate { get; set; }

        public decimal GrandTotal { get; set; }

        public decimal AmountPaid { get; set; }

        public decimal BalanceDue { get; set; }

        public DateTime? LastPaymentDate { get; set; }
    }

    private IQueryable<InvoiceRow> BuildInvoiceQuery()
    {
        var payments = _context.SalePayments
            .AsNoTracking()
            .GroupBy(x => x.SaleId)
            .Select(g => new
            {
                SaleId = g.Key,

                AmountPaid = g.Sum(x => x.Amount),

                LastPaymentDate =
                    g.Max(x => (DateTime?)x.PaidAt)
            });

        var query =
            from sale in _context.Sales.AsNoTracking()

            where !sale.IsDeleted
                && sale.Status == "Completed"

            join payment in payments
                on sale.SaleId equals payment.SaleId
                into paymentGroup

            from payment in paymentGroup.DefaultIfEmpty()

            select new InvoiceRow
            {
                SaleId = sale.SaleId,

                CustomerId = sale.CustomerId,

                SaleDate = sale.SaleDate,

                GrandTotal = sale.GrandTotal,

                AmountPaid =
                    (decimal?)payment.AmountPaid ?? 0m,

                BalanceDue =
                    sale.GrandTotal -
                    ((decimal?)payment.AmountPaid ?? 0m),

                LastPaymentDate =
                    payment.LastPaymentDate
            };

        return query;
    }

    private IQueryable<CustomerReceivableResponse>
        BuildCustomerQuery()
    {
        var balances = BuildInvoiceQuery()
            .Where(x => x.CustomerId.HasValue)
            .GroupBy(x => x.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,

                TotalInvoices = g.Count(),

                UnpaidInvoices = g.Count(x =>
                    x.AmountPaid == 0m &&
                    x.BalanceDue > 0m),

                PartiallyPaidInvoices = g.Count(x =>
                    x.AmountPaid > 0m &&
                    x.BalanceDue > 0m),

                PaidInvoices = g.Count(x =>
                    x.BalanceDue <= 0m),

                TotalSales =
                    g.Sum(x => x.GrandTotal),

                TotalPaid =
                    g.Sum(x => x.AmountPaid),

                OutstandingBalance =
                    g.Sum(x =>
                        x.BalanceDue > 0m
                            ? x.BalanceDue
                            : 0m),

                LastSaleDate =
                    g.Max(x => (DateTime?)x.SaleDate),

                LastPaymentDate =
                    g.Max(x => x.LastPaymentDate),

                OldestOutstandingInvoiceDate =
                    g.Min(x =>
                        x.BalanceDue > 0m
                            ? (DateTime?)x.SaleDate
                            : null)
            });

        var query =
            from customer in _context.Customers
                .AsNoTracking()

            join balance in balances
                on (Guid?)customer.CustomerId
                equals balance.CustomerId
                into balanceGroup

            from balance in balanceGroup.DefaultIfEmpty()

            select new CustomerReceivableResponse
            {
                CustomerId = customer.CustomerId,

                CustomerName = customer.CustomerName,

                MobileNumber = customer.MobileNumber,

                Email = customer.Email,

                IsActive = customer.IsActive,

                IsDeleted = customer.IsDeleted,

                CurrencyCode = "OMR",

                TotalInvoices =
                    (int?)balance.TotalInvoices ?? 0,

                UnpaidInvoices =
                    (int?)balance.UnpaidInvoices ?? 0,

                PartiallyPaidInvoices =
                    (int?)balance.PartiallyPaidInvoices ?? 0,

                PaidInvoices =
                    (int?)balance.PaidInvoices ?? 0,

                TotalSales =
                    (decimal?)balance.TotalSales ?? 0m,

                TotalPaid =
                    (decimal?)balance.TotalPaid ?? 0m,

                OutstandingBalance =
                    (decimal?)balance.OutstandingBalance ?? 0m,

                LastSaleDate = balance.LastSaleDate,

                LastPaymentDate = balance.LastPaymentDate,

                OldestOutstandingInvoiceDate =
                    balance.OldestOutstandingInvoiceDate
            };

        return query;
    }

    public async Task<ReceivableSummaryResponse>
        GetSummaryAsync(
            CancellationToken cancellationToken = default)
    {
        var invoices = BuildInvoiceQuery();

        var summary = await invoices
            .GroupBy(x => 1)
            .Select(g => new ReceivableSummaryResponse
            {
                CurrencyCode = "OMR",

                TotalInvoices = g.Count(),

                UnpaidInvoices = g.Count(x =>
                    x.AmountPaid == 0m &&
                    x.BalanceDue > 0m),

                PartiallyPaidInvoices = g.Count(x =>
                    x.AmountPaid > 0m &&
                    x.BalanceDue > 0m),

                PaidInvoices = g.Count(x =>
                    x.BalanceDue <= 0m),

                TotalSales =
                    g.Sum(x => x.GrandTotal),

                TotalPaid =
                    g.Sum(x => x.AmountPaid),

                OutstandingBalance =
                    g.Sum(x =>
                        x.CustomerId.HasValue &&
                        x.BalanceDue > 0m
                            ? x.BalanceDue
                            : 0m),

                UnassignedOutstandingBalance =
                    g.Sum(x =>
                        !x.CustomerId.HasValue &&
                        x.BalanceDue > 0m
                            ? x.BalanceDue
                            : 0m)
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? new ReceivableSummaryResponse();

        summary.TotalCustomers = await _context.Customers
            .AsNoTracking()
            .CountAsync(
                x => !x.IsDeleted,
                cancellationToken);

        summary.CustomersWithOutstanding = await invoices
            .Where(x =>
                x.CustomerId.HasValue &&
                x.BalanceDue > 0m)
            .Select(x => x.CustomerId)
            .Distinct()
            .CountAsync(cancellationToken);

        return summary;
    }

    public async Task<
        ReceivablePagedResponse<CustomerReceivableResponse>>
        GetAllAsync(
            string? search,
            bool outstandingOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var query = BuildCustomerQuery();

        query = query.Where(x =>
            !x.IsDeleted || x.TotalInvoices > 0);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(x =>
                x.CustomerName.Contains(term) ||
                (x.MobileNumber != null &&
                 x.MobileNumber.Contains(term)) ||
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
            .ThenBy(x => x.CustomerName)
            .ThenBy(x => x.CustomerId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new ReceivablePagedResponse<
            CustomerReceivableResponse>
        {
            Items = items,

            Page = page,

            PageSize = pageSize,

            TotalCount = totalCount
        };
    }

    public async Task<CustomerReceivableResponse?>
        GetByCustomerIdAsync(
            Guid customerId,
            CancellationToken cancellationToken = default)
    {
        return await BuildCustomerQuery()
            .FirstOrDefaultAsync(
                x => x.CustomerId == customerId,
                cancellationToken);
    }

    public async Task<
        ReceivablePagedResponse<ReceivableInvoiceResponse>?>
        GetInvoicesAsync(
            Guid customerId,
            string? paymentStatus,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var customerExists = await _context.Customers
            .AsNoTracking()
            .AnyAsync(
                x => x.CustomerId == customerId,
                cancellationToken);

        if (!customerExists)
            return null;

        var query = BuildInvoiceQuery()
            .Where(x => x.CustomerId == customerId);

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

        return await LoadInvoicePageAsync(
            query,
            page,
            pageSize,
            cancellationToken);
    }

    public async Task<
        ReceivablePagedResponse<ReceivableInvoiceResponse>>
        GetUnassignedInvoicesAsync(
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var query = BuildInvoiceQuery()
            .Where(x =>
                !x.CustomerId.HasValue &&
                x.BalanceDue > 0m);

        return await LoadInvoicePageAsync(
            query,
            page,
            pageSize,
            cancellationToken);
    }

    private async Task<
        ReceivablePagedResponse<ReceivableInvoiceResponse>>
        LoadInvoicePageAsync(
            IQueryable<InvoiceRow> query,
            int page,
            int pageSize,
            CancellationToken cancellationToken)
    {
        var totalCount = await query
            .CountAsync(cancellationToken);

        var saleIds = await query
            .OrderByDescending(x => x.SaleDate)
            .ThenByDescending(x => x.SaleId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => x.SaleId)
            .ToListAsync(cancellationToken);

        if (saleIds.Count == 0)
        {
            return new ReceivablePagedResponse<
                ReceivableInvoiceResponse>
            {
                Page = page,

                PageSize = pageSize,

                TotalCount = totalCount
            };
        }

        var sales = await _context.Sales
            .AsNoTracking()
            .Where(x =>
                saleIds.Contains(x.SaleId) &&
                !x.IsDeleted &&
                x.Status == "Completed")
            .Include(x => x.Payments)
            .ToListAsync(cancellationToken);

        var items = sales
            .OrderByDescending(x => x.SaleDate)
            .ThenByDescending(x => x.SaleId)
            .Select(MapInvoice)
            .ToList();

        return new ReceivablePagedResponse<
            ReceivableInvoiceResponse>
        {
            Items = items,

            Page = page,

            PageSize = pageSize,

            TotalCount = totalCount
        };
    }

    private static ReceivableInvoiceResponse MapInvoice(
        Sale sale)
    {
        return new ReceivableInvoiceResponse
        {
            SaleId = sale.SaleId,

            CustomerId = sale.CustomerId,

            InvoiceNumber = sale.InvoiceNumber,

            SaleDate = sale.SaleDate,

            CurrencyCode = sale.CurrencyCode,

            SubTotal = sale.SubTotal,

            DiscountAmount = sale.DiscountAmount,

            LabourCharge = sale.LabourCharge,

            VATAmount = sale.VATAmount,

            GrandTotal = sale.GrandTotal,

            Status = sale.Status,

            Payments = sale.Payments
                .OrderByDescending(x => x.PaidAt)
                .ThenByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.SalePaymentId)
                .Select(x => new ReceivablePaymentResponse
                {
                    SalePaymentId = x.SalePaymentId,

                    SaleId = x.SaleId,

                    Amount = x.Amount,

                    PaymentMethod = x.PaymentMethod,

                    PaymentReference = x.PaymentReference,

                    PaidAt = x.PaidAt,

                    Notes = x.Notes,

                    CreatedAt = x.CreatedAt
                })
                .ToList()
        };
    }
}