using AutoGarage.Application.Features.Reports.Common;
using AutoGarage.Application.Features.Reports.Customers;
using AutoGarage.Application.Features.Reports.Expenses;
using AutoGarage.Application.Features.Reports.Inventory;
using AutoGarage.Application.Features.Reports.ProductPerformance;
using AutoGarage.Application.Features.Reports.Purchases;
using AutoGarage.Application.Features.Reports.Sales;
using AutoGarage.Application.Features.Reports.StockMovements;
using AutoGarage.Application.Features.Reports.Suppliers;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Constants;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class ReportRepository : IReportRepository
{
    private readonly AutoGarageDbContext _context;

    public ReportRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    // =====================================================
    // CONSISTENT REPORT EXECUTION
    // =====================================================

    private async Task<T> ReadConsistentlyAsync<T>(
        Func<Task<T>> action,
        CancellationToken cancellationToken)
    {
        // Reuse an existing transaction when called
        // by the report export service.

        if (_context.Database.CurrentTransaction != null)
        {
            return await action();
        }

        var strategy =
            _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var result = await action();

            await transaction.CommitAsync(
                cancellationToken);

            return result;
        });
    }

    // =====================================================
    // SALES REPORT QUERY
    // =====================================================

    private IQueryable<SalesReportItemResponse>
        BuildSalesReportQuery(
            SalesReportRequest request)
    {
        var (startDate, endDateExclusive) =
            ReportValidation.GetDateBounds(
                request.FromDate!.Value,
                request.ToDate!.Value);

        // Base sales query

        var sales = _context.Sales
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Completed" &&
                x.SaleDate >= startDate &&
                x.SaleDate < endDateExclusive);

        // Customer filter

        if (request.CustomerId.HasValue)
        {
            sales = sales.Where(x =>
                x.CustomerId == request.CustomerId.Value);
        }

        // Sales without an assigned customer

        if (request.UnassignedCustomerOnly)
        {
            sales = sales.Where(x =>
                x.CustomerId == null);
        }

        // Product filter
        // Includes the complete matching invoice.

        if (request.ProductId.HasValue)
        {
            sales = sales.Where(x =>
                x.SaleItems.Any(i =>
                    i.ProductId ==
                    request.ProductId.Value));
        }

        // Search filter

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;

            sales = sales.Where(x =>
                x.InvoiceNumber.Contains(search) ||

                (x.Notes != null &&
                 x.Notes.Contains(search)) ||

                (x.Customer != null &&
                 x.Customer.CustomerName.Contains(search)) ||

                (x.Customer != null &&
                 x.Customer.MobileNumber != null &&
                 x.Customer.MobileNumber.Contains(search)) ||

                x.SaleItems.Any(i =>
                    i.Product != null &&
                    (
                        i.Product.ProductCode.Contains(search) ||

                        i.Product.ProductName.Contains(search)
                    )));
        }

        // Aggregate customer payments by invoice.
        // Keep payment amounts separate from invoice totals.

        var payments = _context.SalePayments
            .AsNoTracking()

            .GroupBy(x => x.SaleId)

            .Select(g => new
            {
                SaleId = g.Key,

                AmountPaid = g.Sum(x => x.Amount)
            });

        // Aggregate invoice items independently.
        // This prevents multiplication of item and payment rows.

        var items = _context.SaleItems
            .AsNoTracking()

            .GroupBy(x => x.SaleId)

            .Select(g => new
            {
                SaleId = g.Key,

                TotalItems = g.Count(),

                TotalQuantity = g.Sum(x =>
                    (long)x.Quantity)
            });

        // Join transaction, payment and item totals.

        var query =
            from sale in sales

            join payment in payments
                on sale.SaleId equals payment.SaleId
                into salePayments

            from payment in salePayments.DefaultIfEmpty()

            join item in items
                on sale.SaleId equals item.SaleId
                into saleItems

            from item in saleItems.DefaultIfEmpty()

            select new SalesReportItemResponse
            {
                SaleId = sale.SaleId,

                InvoiceNumber = sale.InvoiceNumber,

                CustomerId = sale.CustomerId,

                CustomerName = sale.Customer != null
                    ? sale.Customer.CustomerName
                    : null,

                SaleDate = sale.SaleDate,

                CurrencyCode = sale.CurrencyCode,

                TotalItems =
                    (int?)item.TotalItems ?? 0,

                TotalQuantity =
                    (long?)item.TotalQuantity ?? 0L,

                SubTotal = sale.SubTotal,

                DiscountAmount = sale.DiscountAmount,

                LabourCharge = sale.LabourCharge,

                VATAmount = sale.VATAmount,

                GrandTotal = sale.GrandTotal,

                CostOfGoodsSold = sale.CostOfGoodsSold,

                AmountPaid =
                    (decimal?)payment.AmountPaid ?? 0m,

                Status = sale.Status
            };

        // Payment status filtering.
        // Compare amounts directly instead of subtracting
        // SQL decimal aggregate results.

        query = request.PaymentStatus switch
        {
            PaymentStatuses.Paid =>
                query.Where(x =>
                    x.AmountPaid >= x.GrandTotal),

            PaymentStatuses.PartiallyPaid =>
                query.Where(x =>
                    x.AmountPaid > 0m &&
                    x.AmountPaid < x.GrandTotal),

            PaymentStatuses.Unpaid =>
                query.Where(x =>
                    x.AmountPaid <= 0m &&
                    x.AmountPaid < x.GrandTotal),

            _ => query
        };

        return query;
    }

    // =====================================================
    // SALES REPORT SUMMARY
    // =====================================================

    private async Task<SalesReportSummaryResponse>
        BuildSalesSummaryAsync(
            IQueryable<SalesReportItemResponse> query,
            CancellationToken cancellationToken)
    {
        var totals = await query

            .GroupBy(x => 1)

            .Select(g => new
            {
                TotalInvoices = g.Count(),

                PaidInvoices = g.Count(x =>
                    x.AmountPaid >= x.GrandTotal),

                PartiallyPaidInvoices = g.Count(x =>
                    x.AmountPaid > 0m &&
                    x.AmountPaid < x.GrandTotal),

                UnpaidInvoices = g.Count(x =>
                    x.AmountPaid <= 0m &&
                    x.AmountPaid < x.GrandTotal),

                TotalItems = g.Sum(x =>
                    (long)x.TotalItems),

                TotalQuantity = g.Sum(x =>
                    x.TotalQuantity),

                SubTotal = g.Sum(x =>
                    x.SubTotal),

                DiscountAmount = g.Sum(x =>
                    x.DiscountAmount),

                LabourCharge = g.Sum(x =>
                    x.LabourCharge),

                VATAmount = g.Sum(x =>
                    x.VATAmount),

                GrandTotal = g.Sum(x =>
                    x.GrandTotal),

                CostOfGoodsSold = g.Sum(x =>
                    x.CostOfGoodsSold),

                AmountPaid = g.Sum(x =>
                    x.AmountPaid),

                // Outstanding invoice totals

                OutstandingGrandTotal = g.Sum(x =>
                    x.GrandTotal > x.AmountPaid
                        ? x.GrandTotal
                        : 0m),

                OutstandingAmountPaid = g.Sum(x =>
                    x.GrandTotal > x.AmountPaid
                        ? x.AmountPaid
                        : 0m),

                // Overpaid invoice totals

                OverpaidGrandTotal = g.Sum(x =>
                    x.AmountPaid > x.GrandTotal
                        ? x.GrandTotal
                        : 0m),

                OverpaidAmountPaid = g.Sum(x =>
                    x.AmountPaid > x.GrandTotal
                        ? x.AmountPaid
                        : 0m)
            })

            .FirstOrDefaultAsync(cancellationToken);

        if (totals is null)
        {
            return new SalesReportSummaryResponse();
        }

        return new SalesReportSummaryResponse
        {
            TotalInvoices = totals.TotalInvoices,

            PaidInvoices = totals.PaidInvoices,

            PartiallyPaidInvoices =
                totals.PartiallyPaidInvoices,

            UnpaidInvoices = totals.UnpaidInvoices,

            TotalItems = totals.TotalItems,

            TotalQuantity = totals.TotalQuantity,

            SubTotal = totals.SubTotal,

            DiscountAmount = totals.DiscountAmount,

            LabourCharge = totals.LabourCharge,

            VATAmount = totals.VATAmount,

            GrandTotal = totals.GrandTotal,

            CostOfGoodsSold = totals.CostOfGoodsSold,

            AmountPaid = totals.AmountPaid,

            // Subtraction happens in C#, preserving
            // three-decimal OMR precision.

            OutstandingBalance =
                totals.OutstandingGrandTotal -
                totals.OutstandingAmountPaid,

            OverpaidAmount =
                totals.OverpaidAmountPaid -
                totals.OverpaidGrandTotal
        };
    }

    // =====================================================
    // GET SALES REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        SalesReportItemResponse,
        SalesReportSummaryResponse>>
        GetSalesReportAsync(
            SalesReportRequest request,
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            var query = BuildSalesReportQuery(request);

            // Summary is calculated before pagination.

            var summary = await BuildSalesSummaryAsync(
                query,
                cancellationToken);

            var items = await query

                .OrderByDescending(x => x.SaleDate)

                .ThenByDescending(x => x.SaleId)

                .Skip(
                    (request.Page - 1) *
                    request.PageSize)

                .Take(request.PageSize)

                .ToListAsync(cancellationToken);

            return new ReportPagedResponse<
                SalesReportItemResponse,
                SalesReportSummaryResponse>
            {
                FromDate = request.FromDate,

                ToDate = request.ToDate,

                CurrencyCode = "OMR",

                GeneratedAtUtc = DateTime.UtcNow,

                Summary = summary,

                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = summary.TotalInvoices
            };

        }, cancellationToken);
    }

    // =====================================================
    // PURCHASE REPORT QUERY
    // =====================================================

    private IQueryable<PurchaseReportItemResponse>
        BuildPurchaseReportQuery(
            PurchaseReportRequest request)
    {
        var (startDate, endDateExclusive) =
            ReportValidation.GetDateBounds(
                request.FromDate!.Value,
                request.ToDate!.Value);

        // Base purchase query

        var purchases = _context.Purchases
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Received" &&
                x.PurchaseDate >= startDate &&
                x.PurchaseDate < endDateExclusive);

        // Supplier filter

        if (request.SupplierId.HasValue)
        {
            purchases = purchases.Where(x =>
                x.SupplierId ==
                request.SupplierId.Value);
        }

        // Product filter

        if (request.ProductId.HasValue)
        {
            purchases = purchases.Where(x =>
                x.PurchaseItems.Any(i =>
                    i.ProductId ==
                    request.ProductId.Value));
        }

        // Search filter

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;

            purchases = purchases.Where(x =>
                x.PurchaseNumber.Contains(search) ||

                (x.Notes != null &&
                 x.Notes.Contains(search)) ||

                (x.Supplier != null &&
                 x.Supplier.CompanyName.Contains(search)) ||

                (x.Supplier != null &&
                 x.Supplier.Mobile != null &&
                 x.Supplier.Mobile.Contains(search)) ||

                x.PurchaseItems.Any(i =>
                    i.Product != null &&
                    (
                        i.Product.ProductCode.Contains(search) ||

                        i.Product.ProductName.Contains(search)
                    )));
        }

        // Aggregate supplier payments

        var payments = _context.PurchasePayments
            .AsNoTracking()

            .GroupBy(x => x.PurchaseId)

            .Select(g => new
            {
                PurchaseId = g.Key,

                AmountPaid = g.Sum(x => x.Amount)
            });

        // Aggregate purchase items

        var items = _context.PurchaseItems
            .AsNoTracking()

            .GroupBy(x => x.PurchaseId)

            .Select(g => new
            {
                PurchaseId = g.Key,

                TotalItems = g.Count(),

                TotalQuantity = g.Sum(x =>
                    (long)x.Quantity)
            });

        // Join purchases, payments and item totals

        var query =
            from purchase in purchases

            join payment in payments
                on purchase.PurchaseId
                equals payment.PurchaseId
                into purchasePayments

            from payment in purchasePayments.DefaultIfEmpty()

            join item in items
                on purchase.PurchaseId
                equals item.PurchaseId
                into purchaseItems

            from item in purchaseItems.DefaultIfEmpty()

            select new PurchaseReportItemResponse
            {
                PurchaseId = purchase.PurchaseId,

                PurchaseNumber = purchase.PurchaseNumber,

                SupplierId = purchase.SupplierId,

                SupplierName = purchase.Supplier != null
                    ? purchase.Supplier.CompanyName
                    : string.Empty,

                PurchaseDate = purchase.PurchaseDate,

                CurrencyCode = purchase.CurrencyCode,

                TotalItems =
                    (int?)item.TotalItems ?? 0,

                TotalQuantity =
                    (long?)item.TotalQuantity ?? 0L,

                SubTotal = purchase.SubTotal,

                DiscountAmount = purchase.DiscountAmount,

                VATAmount = purchase.VATAmount,

                GrandTotal = purchase.GrandTotal,

                AmountPaid =
                    (decimal?)payment.AmountPaid ?? 0m,

                Status = purchase.Status
            };

        // Payment status filtering

        query = request.PaymentStatus switch
        {
            PaymentStatuses.Paid =>
                query.Where(x =>
                    x.AmountPaid >= x.GrandTotal),

            PaymentStatuses.PartiallyPaid =>
                query.Where(x =>
                    x.AmountPaid > 0m &&
                    x.AmountPaid < x.GrandTotal),

            PaymentStatuses.Unpaid =>
                query.Where(x =>
                    x.AmountPaid <= 0m &&
                    x.AmountPaid < x.GrandTotal),

            _ => query
        };

        return query;
    }

    // =====================================================
    // PURCHASE REPORT SUMMARY
    // =====================================================

    private async Task<PurchaseReportSummaryResponse>
        BuildPurchaseSummaryAsync(
            IQueryable<PurchaseReportItemResponse> query,
            CancellationToken cancellationToken)
    {
        var totals = await query

            .GroupBy(x => 1)

            .Select(g => new
            {
                TotalPurchases = g.Count(),

                PaidPurchases = g.Count(x =>
                    x.AmountPaid >= x.GrandTotal),

                PartiallyPaidPurchases = g.Count(x =>
                    x.AmountPaid > 0m &&
                    x.AmountPaid < x.GrandTotal),

                UnpaidPurchases = g.Count(x =>
                    x.AmountPaid <= 0m &&
                    x.AmountPaid < x.GrandTotal),

                TotalItems = g.Sum(x =>
                    (long)x.TotalItems),

                TotalQuantity = g.Sum(x =>
                    x.TotalQuantity),

                SubTotal = g.Sum(x =>
                    x.SubTotal),

                DiscountAmount = g.Sum(x =>
                    x.DiscountAmount),

                VATAmount = g.Sum(x =>
                    x.VATAmount),

                GrandTotal = g.Sum(x =>
                    x.GrandTotal),

                AmountPaid = g.Sum(x =>
                    x.AmountPaid),

                // Outstanding purchase totals

                OutstandingGrandTotal = g.Sum(x =>
                    x.GrandTotal > x.AmountPaid
                        ? x.GrandTotal
                        : 0m),

                OutstandingAmountPaid = g.Sum(x =>
                    x.GrandTotal > x.AmountPaid
                        ? x.AmountPaid
                        : 0m),

                // Overpaid purchase totals

                OverpaidGrandTotal = g.Sum(x =>
                    x.AmountPaid > x.GrandTotal
                        ? x.GrandTotal
                        : 0m),

                OverpaidAmountPaid = g.Sum(x =>
                    x.AmountPaid > x.GrandTotal
                        ? x.AmountPaid
                        : 0m)
            })

            .FirstOrDefaultAsync(cancellationToken);

        if (totals is null)
        {
            return new PurchaseReportSummaryResponse();
        }

        return new PurchaseReportSummaryResponse
        {
            TotalPurchases = totals.TotalPurchases,

            PaidPurchases = totals.PaidPurchases,

            PartiallyPaidPurchases =
                totals.PartiallyPaidPurchases,

            UnpaidPurchases = totals.UnpaidPurchases,

            TotalItems = totals.TotalItems,

            TotalQuantity = totals.TotalQuantity,

            SubTotal = totals.SubTotal,

            DiscountAmount = totals.DiscountAmount,

            VATAmount = totals.VATAmount,

            GrandTotal = totals.GrandTotal,

            AmountPaid = totals.AmountPaid,

            OutstandingBalance =
                totals.OutstandingGrandTotal -
                totals.OutstandingAmountPaid,

            OverpaidAmount =
                totals.OverpaidAmountPaid -
                totals.OverpaidGrandTotal
        };
    }

    // =====================================================
    // GET PURCHASE REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        PurchaseReportItemResponse,
        PurchaseReportSummaryResponse>>
        GetPurchaseReportAsync(
            PurchaseReportRequest request,
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            var query = BuildPurchaseReportQuery(request);

            var summary = await BuildPurchaseSummaryAsync(
                query,
                cancellationToken);

            var items = await query

                .OrderByDescending(x => x.PurchaseDate)

                .ThenByDescending(x => x.PurchaseId)

                .Skip(
                    (request.Page - 1) *
                    request.PageSize)

                .Take(request.PageSize)

                .ToListAsync(cancellationToken);

            return new ReportPagedResponse<
                PurchaseReportItemResponse,
                PurchaseReportSummaryResponse>
            {
                FromDate = request.FromDate,

                ToDate = request.ToDate,

                CurrencyCode = "OMR",

                GeneratedAtUtc = DateTime.UtcNow,

                Summary = summary,

                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = summary.TotalPurchases
            };

        }, cancellationToken);
    }

    // =====================================================
    // INVENTORY REPORT QUERY
    // =====================================================

    private IQueryable<InventoryReportItemResponse>
        BuildInventoryReportQuery(
            InventoryReportRequest request)
    {
        // Current active products

        var products = _context.Products
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.IsActive);

        // Category filter

        if (request.CategoryId.HasValue)
        {
            products = products.Where(x =>
                x.CategoryId ==
                request.CategoryId.Value);
        }

        // Product filter

        if (request.ProductId.HasValue)
        {
            products = products.Where(x =>
                x.ProductId ==
                request.ProductId.Value);
        }

        // Brand filter

        if (!string.IsNullOrWhiteSpace(request.Brand))
        {
            var brand = request.Brand;

            products = products.Where(x =>
                x.Brand != null &&
                x.Brand == brand);
        }

        // Search filter

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;

            products = products.Where(x =>
                x.ProductCode.Contains(search) ||

                x.ProductName.Contains(search) ||

                (x.Brand != null &&
                 x.Brand.Contains(search)) ||

                (x.Category != null &&
                 x.Category.CategoryName.Contains(search)) ||

                x.ProductBarcodes.Any(b =>
                    b.Barcode.Contains(search)));
        }

        // Aggregate available FIFO lots by product.
        // This prevents duplication of product rows.

        var inventoryLots = _context.InventoryLots
            .AsNoTracking()

            .Where(x =>
                !x.IsExhausted &&
                x.RemainingQuantity > 0)

            .GroupBy(x => x.ProductId)

            .Select(g => new
            {
                ProductId = g.Key,

                AvailableLots = g.Count(),

                FIFOAvailableQuantity = g.Sum(x =>
                    (long)x.RemainingQuantity),

                InventoryValue = g.Sum(x =>
                    x.RemainingQuantity *
                    x.UnitCost)
            });

        // Join products, stock balances and FIFO totals.

        var query =
            from product in products

            join balance in _context.StockBalances
                .AsNoTracking()

                on product.ProductId equals balance.ProductId
                into balances

            from balance in balances.DefaultIfEmpty()

            join lot in inventoryLots

                on product.ProductId equals lot.ProductId
                into lots

            from lot in lots.DefaultIfEmpty()

            select new InventoryReportItemResponse
            {
                ProductId = product.ProductId,

                ProductCode = product.ProductCode,

                ProductName = product.ProductName,

                CategoryId = product.CategoryId,

                CategoryName = product.Category != null
                    ? product.Category.CategoryName
                    : null,

                Brand = product.Brand,

                Unit = product.Unit,

                CurrencyCode = "OMR",

                SellingPrice = product.SellingPrice,

                AvailableStock =
                    (int?)balance.QuantityOnHand ?? 0,

                FIFOAvailableQuantity =
                    (long?)lot.FIFOAvailableQuantity ?? 0L,

                MinimumStock = product.MinimumStock,

                RestockLevel = product.RestockLevel,

                AvailableLots =
                    (int?)lot.AvailableLots ?? 0,

                InventoryValue =
                    (decimal?)lot.InventoryValue ?? 0m,

                LastMovementAt =
                    balance == null
                        ? (DateTime?)null
                        : balance.LastMovementAt
            };

        // Apply stock status filter using mapped values.
        // Do not filter using computed DTO properties.

        query = request.StockStatus switch
        {
            "OutOfStock" =>
                query.Where(x =>
                    x.AvailableStock <= 0),

            "Critical" =>
                query.Where(x =>
                    x.AvailableStock > 0 &&
                    x.AvailableStock <= x.MinimumStock),

            "LowStock" =>
                query.Where(x =>
                    x.AvailableStock > 0 &&
                    x.AvailableStock > x.MinimumStock &&
                    x.AvailableStock <= x.RestockLevel),

            "InStock" =>
                query.Where(x =>
                    x.AvailableStock > 0 &&
                    x.AvailableStock > x.MinimumStock &&
                    x.AvailableStock > x.RestockLevel),

            _ => query
        };

        // Include all stock alert categories.

        if (request.LowStockOnly)
        {
            query = query.Where(x =>
                x.AvailableStock <= 0 ||

                x.AvailableStock <= x.MinimumStock ||

                x.AvailableStock <= x.RestockLevel);
        }

        return query;
    }

    // =====================================================
    // INVENTORY REPORT SUMMARY
    // =====================================================

    private async Task<InventoryReportSummaryResponse>
        BuildInventorySummaryAsync(
            IQueryable<InventoryReportItemResponse> query,
            CancellationToken cancellationToken)
    {
        var totals = await query
            .GroupBy(x => 1)
            .Select(g => new
            {
                TotalProducts = g.Count(),

                OutOfStockProducts = g.Count(x =>
                    x.AvailableStock <= 0),

                CriticalStockProducts = g.Count(x =>
                    x.AvailableStock > 0 &&
                    x.AvailableStock <= x.MinimumStock),

                LowStockProducts = g.Count(x =>
                    x.AvailableStock > 0 &&
                    x.AvailableStock > x.MinimumStock &&
                    x.AvailableStock <= x.RestockLevel),

                InStockProducts = g.Count(x =>
                    x.AvailableStock > 0 &&
                    x.AvailableStock > x.MinimumStock &&
                    x.AvailableStock > x.RestockLevel),

                TotalAvailableQuantity = g.Sum(x =>
                    (long)x.AvailableStock),

                TotalFIFOAvailableQuantity = g.Sum(x =>
                    x.FIFOAvailableQuantity),

                TotalAvailableLots = g.Sum(x =>
                    (long)x.AvailableLots),

                ProductsWithStockMismatch = g.Count(x =>
                    (long)x.AvailableStock !=
                    x.FIFOAvailableQuantity),

                TotalSuggestedRestockQuantity = g.Sum(x =>
                    x.AvailableStock < x.RestockLevel
                        ? ((long)x.RestockLevel -
                           x.AvailableStock > int.MaxValue
                            ? (long)int.MaxValue
                            : (long)x.RestockLevel -
                              x.AvailableStock)
                        : 0L),

                TotalInventoryValue = g.Sum(x =>
                    x.InventoryValue),

                TotalEstimatedSellingValue = g.Sum(x =>
                    x.AvailableStock * x.SellingPrice)
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (totals is null)
        {
            return new InventoryReportSummaryResponse();
        }

        return new InventoryReportSummaryResponse
        {
            TotalProducts =
                totals.TotalProducts,

            InStockProducts =
                totals.InStockProducts,

            LowStockProducts =
                totals.LowStockProducts,

            CriticalStockProducts =
                totals.CriticalStockProducts,

            OutOfStockProducts =
                totals.OutOfStockProducts,

            TotalAvailableQuantity =
                totals.TotalAvailableQuantity,

            TotalFIFOAvailableQuantity =
                totals.TotalFIFOAvailableQuantity,

            TotalAvailableLots =
                totals.TotalAvailableLots,

            TotalSuggestedRestockQuantity =
                totals.TotalSuggestedRestockQuantity,

            ProductsWithStockMismatch =
                totals.ProductsWithStockMismatch,

            TotalInventoryValue =
                totals.TotalInventoryValue,

            TotalEstimatedSellingValue =
                totals.TotalEstimatedSellingValue
        };
    }

    // =====================================================
    // GET INVENTORY REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        InventoryReportItemResponse,
        InventoryReportSummaryResponse>>
        GetInventoryReportAsync(
            InventoryReportRequest request,
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            var query =
                BuildInventoryReportQuery(request);

            var summary =
                await BuildInventorySummaryAsync(
                    query,
                    cancellationToken);

            var orderedQuery = request.SortBy switch
            {
                "ProductName" =>
                    query.OrderBy(x =>
                        x.ProductName),

                "Quantity" =>
                    query.OrderByDescending(x =>
                        x.AvailableStock),

                "InventoryValue" =>
                    query.OrderByDescending(x =>
                        x.InventoryValue),

                "StockStatus" =>
                    query.OrderBy(x =>
                        x.AvailableStock <= 0
                            ? 0
                            : x.AvailableStock <= x.MinimumStock
                                ? 1
                                : x.AvailableStock <= x.RestockLevel
                                    ? 2
                                    : 3)
                        .ThenBy(x =>
                            x.AvailableStock),

                _ => throw new ArgumentException(
                    "Invalid inventory report sort option.")
            };

            var items = await orderedQuery
                .ThenBy(x => x.ProductName)
                .ThenBy(x => x.ProductId)
                .Skip(
                    (request.Page - 1) *
                    request.PageSize)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);

            return new ReportPagedResponse<
                InventoryReportItemResponse,
                InventoryReportSummaryResponse>
            {
                FromDate = null,

                ToDate = null,

                CurrencyCode = "OMR",

                GeneratedAtUtc = DateTime.UtcNow,

                Summary = summary,

                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = summary.TotalProducts
            };

        }, cancellationToken);
    }

    // =====================================================
    // STOCK MOVEMENT REPORT QUERY
    // =====================================================

    private IQueryable<StockMovementReportItemResponse>
        BuildStockMovementReportQuery(
            StockMovementReportRequest request)
    {
        var (startDate, endDateExclusive) =
            ReportValidation.GetDateBounds(
                request.FromDate!.Value,
                request.ToDate!.Value);

        // Include historical movements, even when the
        // originating product or transaction is deleted.

        var movements = _context.StockMovements
            .AsNoTracking()
            .Where(x =>
                x.MovementDate >= startDate &&
                x.MovementDate < endDateExclusive);

        // Product filter

        if (request.ProductId.HasValue)
        {
            movements = movements.Where(x =>
                x.ProductId ==
                request.ProductId.Value);
        }

        // Category filter

        if (request.CategoryId.HasValue)
        {
            movements = movements.Where(x =>
                x.Product != null &&
                x.Product.CategoryId ==
                request.CategoryId.Value);
        }

        // FIFO lot filter

        if (request.InventoryLotId.HasValue)
        {
            movements = movements.Where(x =>
                x.InventoryLotId ==
                request.InventoryLotId.Value);
        }

        // Movement type filter

        if (!string.IsNullOrWhiteSpace(
            request.MovementType))
        {
            var movementType = request.MovementType;

            movements = movements.Where(x =>
                x.MovementType == movementType);
        }

        // Reference type filter

        if (!string.IsNullOrWhiteSpace(
            request.ReferenceType))
        {
            var referenceType = request.ReferenceType;

            movements = movements.Where(x =>
                x.ReferenceType == referenceType);
        }

        // Reference ID filter

        if (request.ReferenceId.HasValue)
        {
            movements = movements.Where(x =>
                x.ReferenceId ==
                request.ReferenceId.Value);
        }

        // Direction filter

        movements = request.Direction switch
        {
            "In" =>
                movements.Where(x =>
                    x.QuantityIn > 0),

            "Out" =>
                movements.Where(x =>
                    x.QuantityOut > 0),

            _ => movements
        };

        // Search filter

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;

            movements = movements.Where(x =>
                x.MovementType.Contains(search) ||

                (x.ReferenceType != null &&
                 x.ReferenceType.Contains(search)) ||

                (x.Notes != null &&
                 x.Notes.Contains(search)) ||

                (x.Product != null &&
                 x.Product.ProductCode.Contains(search)) ||

                (x.Product != null &&
                 x.Product.ProductName.Contains(search)) ||

                (x.Product != null &&
                 x.Product.Brand != null &&
                 x.Product.Brand.Contains(search)));
        }

        return movements.Select(x =>
            new StockMovementReportItemResponse
            {
                StockMovementId =
                    x.StockMovementId,

                ProductId =
                    x.ProductId,

                ProductCode =
                    x.Product != null
                        ? x.Product.ProductCode
                        : string.Empty,

                ProductName =
                    x.Product != null
                        ? x.Product.ProductName
                        : string.Empty,

                CategoryId =
                    x.Product != null
                        ? x.Product.CategoryId
                        : Guid.Empty,

                CategoryName =
                    x.Product != null &&
                    x.Product.Category != null
                        ? x.Product.Category.CategoryName
                        : null,

                Brand =
                    x.Product != null
                        ? x.Product.Brand
                        : null,

                Unit =
                    x.Product != null
                        ? x.Product.Unit
                        : string.Empty,

                InventoryLotId =
                    x.InventoryLotId,

                MovementType =
                    x.MovementType,

                QuantityIn =
                    x.QuantityIn,

                QuantityOut =
                    x.QuantityOut,

                CurrencyCode = "OMR",

                UnitCost =
                    x.UnitCost,

                ReferenceType =
                    x.ReferenceType,

                ReferenceId =
                    x.ReferenceId,

                MovementDate =
                    x.MovementDate,

                Notes =
                    x.Notes,

                CreatedAt =
                    x.CreatedAt
            });
    }

    // =====================================================
    // STOCK MOVEMENT REPORT SUMMARY
    // =====================================================

    private async Task<StockMovementReportSummaryResponse>
        BuildStockMovementSummaryAsync(
            IQueryable<StockMovementReportItemResponse> query,
            CancellationToken cancellationToken)
    {
        var totals = await query
            .GroupBy(x => 1)
            .Select(g => new
            {
                TotalMovements = g.Count(),

                TotalIncomingMovements = g.Count(x =>
                    x.QuantityIn > 0 &&
                    x.QuantityOut == 0),

                TotalOutgoingMovements = g.Count(x =>
                    x.QuantityOut > 0 &&
                    x.QuantityIn == 0),

                TotalMixedMovements = g.Count(x =>
                    x.QuantityIn > 0 &&
                    x.QuantityOut > 0),

                TotalZeroQuantityMovements = g.Count(x =>
                    x.QuantityIn == 0 &&
                    x.QuantityOut == 0),

                TotalQuantityIn = g.Sum(x =>
                    (long)x.QuantityIn),

                TotalQuantityOut = g.Sum(x =>
                    (long)x.QuantityOut),

                TotalIncomingStockValue = g.Sum(x =>
                    x.QuantityIn * x.UnitCost),

                TotalOutgoingStockValue = g.Sum(x =>
                    x.QuantityOut * x.UnitCost)
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (totals is null)
        {
            return new StockMovementReportSummaryResponse();
        }

        var distinctProducts = await query
            .Select(x => x.ProductId)
            .Distinct()
            .CountAsync(cancellationToken);

        return new StockMovementReportSummaryResponse
        {
            TotalMovements =
                totals.TotalMovements,

            TotalIncomingMovements =
                totals.TotalIncomingMovements,

            TotalOutgoingMovements =
                totals.TotalOutgoingMovements,

            TotalMixedMovements =
                totals.TotalMixedMovements,

            TotalZeroQuantityMovements =
                totals.TotalZeroQuantityMovements,

            DistinctProducts =
                distinctProducts,

            TotalQuantityIn =
                totals.TotalQuantityIn,

            TotalQuantityOut =
                totals.TotalQuantityOut,

            TotalIncomingStockValue =
                totals.TotalIncomingStockValue,

            TotalOutgoingStockValue =
                totals.TotalOutgoingStockValue
        };
    }

    // =====================================================
    // GET STOCK MOVEMENT REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        StockMovementReportItemResponse,
        StockMovementReportSummaryResponse>>
        GetStockMovementReportAsync(
            StockMovementReportRequest request,
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            var query =
                BuildStockMovementReportQuery(request);

            var summary =
                await BuildStockMovementSummaryAsync(
                    query,
                    cancellationToken);

            var items = await query
                .OrderByDescending(x =>
                    x.MovementDate)
                .ThenByDescending(x =>
                    x.CreatedAt)
                .ThenByDescending(x =>
                    x.StockMovementId)
                .Skip(
                    (request.Page - 1) *
                    request.PageSize)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);

            return new ReportPagedResponse<
                StockMovementReportItemResponse,
                StockMovementReportSummaryResponse>
            {
                FromDate = request.FromDate,

                ToDate = request.ToDate,

                CurrencyCode = "OMR",

                GeneratedAtUtc = DateTime.UtcNow,

                Summary = summary,

                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = summary.TotalMovements
            };

        }, cancellationToken);
    }

    // =====================================================
    // CUSTOMER REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        CustomerReportItemResponse,
        CustomerReportSummaryResponse>>
        GetCustomerReportAsync(
            CustomerReportRequest request,
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            // Reuse the existing sales report query.

            var sales = BuildSalesReportQuery(
                new SalesReportRequest
                {
                    FromDate = request.FromDate,
                    ToDate = request.ToDate,
                    CustomerId = request.CustomerId
                })
                .Where(x => x.CustomerId.HasValue);

            // Aggregate sales independently for each customer.

            var customerTotals = sales
                .GroupBy(x => x.CustomerId)
                .Select(g => new
                {
                    CustomerId = g.Key,

                    TotalInvoices = g.Count(),

                    PaidInvoices = g.Count(x =>
                        x.AmountPaid >= x.GrandTotal),

                    PartiallyPaidInvoices = g.Count(x =>
                        x.AmountPaid > 0m &&
                        x.AmountPaid < x.GrandTotal),

                    UnpaidInvoices = g.Count(x =>
                        x.AmountPaid <= 0m &&
                        x.AmountPaid < x.GrandTotal),

                    TotalQuantity = g.Sum(x =>
                        x.TotalQuantity),

                    SubTotal = g.Sum(x =>
                        x.SubTotal),

                    DiscountAmount = g.Sum(x =>
                        x.DiscountAmount),

                    LabourCharge = g.Sum(x =>
                        x.LabourCharge),

                    VATAmount = g.Sum(x =>
                        x.VATAmount),

                    GrandTotal = g.Sum(x =>
                        x.GrandTotal),

                    CostOfGoodsSold = g.Sum(x =>
                        x.CostOfGoodsSold),

                    AmountPaid = g.Sum(x =>
                        x.AmountPaid),

                    OutstandingGrandTotal = g.Sum(x =>
                        x.GrandTotal > x.AmountPaid
                            ? x.GrandTotal
                            : 0m),

                    OutstandingAmountPaid = g.Sum(x =>
                        x.GrandTotal > x.AmountPaid
                            ? x.AmountPaid
                            : 0m),

                    OverpaidGrandTotal = g.Sum(x =>
                        x.AmountPaid > x.GrandTotal
                            ? x.GrandTotal
                            : 0m),

                    OverpaidAmountPaid = g.Sum(x =>
                        x.AmountPaid > x.GrandTotal
                            ? x.AmountPaid
                            : 0m),

                    FirstSaleDate = g.Min(x =>
                        x.SaleDate),

                    LastSaleDate = g.Max(x =>
                        x.SaleDate)
                });

            // Include historical customers regardless of
            // their current active or deleted status.

            var customers = _context.Customers
                .AsNoTracking();

            if (request.CustomerId.HasValue)
            {
                customers = customers.Where(x =>
                    x.CustomerId ==
                    request.CustomerId.Value);
            }

            // Search customer master data.

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search;

                customers = customers.Where(x =>
                    x.CustomerName.Contains(search) ||

                    (x.MobileNumber != null &&
                     x.MobileNumber.Contains(search)) ||

                    (x.Email != null &&
                     x.Email.Contains(search)));
            }

            // Join customer information with grouped totals.
            // Only customers with matching sales are included.

            var query =
                from customer in customers

                join total in customerTotals

                    on (Guid?)customer.CustomerId
                    equals total.CustomerId

                select new
                {
                    customer.CustomerId,
                    customer.CustomerName,
                    customer.MobileNumber,
                    customer.Email,
                    customer.IsActive,
                    customer.IsDeleted,

                    total.TotalInvoices,
                    total.PaidInvoices,
                    total.PartiallyPaidInvoices,
                    total.UnpaidInvoices,
                    total.TotalQuantity,
                    total.SubTotal,
                    total.DiscountAmount,
                    total.LabourCharge,
                    total.VATAmount,
                    total.GrandTotal,
                    total.CostOfGoodsSold,
                    total.AmountPaid,
                    total.OutstandingGrandTotal,
                    total.OutstandingAmountPaid,
                    total.OverpaidGrandTotal,
                    total.OverpaidAmountPaid,
                    total.FirstSaleDate,
                    total.LastSaleDate
                };

            // Compare amounts without SQL subtraction.

            if (request.OutstandingOnly)
            {
                query = query.Where(x =>
                    x.OutstandingGrandTotal >
                    x.OutstandingAmountPaid);
            }

            // Load grouped customer rows, not individual sales.

            var rows = await query
                .ToListAsync(cancellationToken);

            // Perform monetary subtraction in C# to
            // preserve three-decimal currency precision.

            var reportItems = rows.Select(x =>
                new CustomerReportItemResponse
                {
                    CustomerId = x.CustomerId,

                    CustomerName = x.CustomerName,

                    MobileNumber = x.MobileNumber,

                    Email = x.Email,

                    IsActive = x.IsActive,

                    IsDeleted = x.IsDeleted,

                    CurrencyCode = "OMR",

                    TotalInvoices = x.TotalInvoices,

                    PaidInvoices = x.PaidInvoices,

                    PartiallyPaidInvoices =
                        x.PartiallyPaidInvoices,

                    UnpaidInvoices = x.UnpaidInvoices,

                    TotalQuantity = x.TotalQuantity,

                    SubTotal = x.SubTotal,

                    DiscountAmount = x.DiscountAmount,

                    LabourCharge = x.LabourCharge,

                    VATAmount = x.VATAmount,

                    GrandTotal = x.GrandTotal,

                    CostOfGoodsSold = x.CostOfGoodsSold,

                    AmountPaid = x.AmountPaid,

                    OutstandingBalance =
                        x.OutstandingGrandTotal -
                        x.OutstandingAmountPaid,

                    OverpaidAmount =
                        x.OverpaidAmountPaid -
                        x.OverpaidGrandTotal,

                    FirstSaleDate = x.FirstSaleDate,

                    LastSaleDate = x.LastSaleDate
                })
                .ToList();

            // Calculate summary across all matching customers.

            var summary = new CustomerReportSummaryResponse
            {
                TotalCustomers = reportItems.Count,

                CustomersWithOutstanding =
                    reportItems.Count(x =>
                        x.OutstandingBalance > 0m),

                TotalInvoices =
                    reportItems.Sum(x => x.TotalInvoices),

                PaidInvoices =
                    reportItems.Sum(x => x.PaidInvoices),

                PartiallyPaidInvoices =
                    reportItems.Sum(x =>
                        x.PartiallyPaidInvoices),

                UnpaidInvoices =
                    reportItems.Sum(x => x.UnpaidInvoices),

                TotalQuantity =
                    reportItems.Sum(x => x.TotalQuantity),

                SubTotal =
                    reportItems.Sum(x => x.SubTotal),

                DiscountAmount =
                    reportItems.Sum(x => x.DiscountAmount),

                LabourCharge =
                    reportItems.Sum(x => x.LabourCharge),

                VATAmount =
                    reportItems.Sum(x => x.VATAmount),

                GrandTotal =
                    reportItems.Sum(x => x.GrandTotal),

                CostOfGoodsSold =
                    reportItems.Sum(x => x.CostOfGoodsSold),

                AmountPaid =
                    reportItems.Sum(x => x.AmountPaid),

                OutstandingBalance =
                    reportItems.Sum(x =>
                        x.OutstandingBalance),

                OverpaidAmount =
                    reportItems.Sum(x => x.OverpaidAmount)
            };

            // Apply sorting using exact C# decimal values.

            var orderedItems = request.SortBy switch
            {
                "Revenue" =>
                    reportItems.OrderByDescending(x =>
                        x.NetSalesRevenue),

                "Profit" =>
                    reportItems.OrderByDescending(x =>
                        x.GrossProfit),

                "Outstanding" =>
                    reportItems.OrderByDescending(x =>
                        x.OutstandingBalance),

                "Transactions" =>
                    reportItems.OrderByDescending(x =>
                        x.TotalInvoices),

                "Name" =>
                    reportItems.OrderBy(x =>
                        x.CustomerName,
                        StringComparer.OrdinalIgnoreCase),

                _ => throw new ArgumentException(
                    "Invalid customer report sort option.")
            };

            var items = orderedItems
                .ThenBy(x =>
                    x.CustomerName,
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.CustomerId)
                .Skip(
                    (request.Page - 1) *
                    request.PageSize)
                .Take(request.PageSize)
                .ToList();

            return new ReportPagedResponse<
                CustomerReportItemResponse,
                CustomerReportSummaryResponse>
            {
                FromDate = request.FromDate,

                ToDate = request.ToDate,

                CurrencyCode = "OMR",

                GeneratedAtUtc = DateTime.UtcNow,

                Summary = summary,

                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = summary.TotalCustomers
            };

        }, cancellationToken);
    }

    // =====================================================
    // SUPPLIER REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        SupplierReportItemResponse,
        SupplierReportSummaryResponse>>
        GetSupplierReportAsync(
            SupplierReportRequest request,
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            // Reuse the existing purchase report query.

            var purchases = BuildPurchaseReportQuery(
                new PurchaseReportRequest
                {
                    FromDate = request.FromDate,

                    ToDate = request.ToDate,

                    SupplierId = request.SupplierId
                });

            // Aggregate purchases independently
            // for each supplier.

            var supplierTotals = purchases
                .GroupBy(x => x.SupplierId)
                .Select(g => new
                {
                    SupplierId = g.Key,

                    TotalPurchases = g.Count(),

                    PaidPurchases = g.Count(x =>
                        x.AmountPaid >= x.GrandTotal),

                    PartiallyPaidPurchases = g.Count(x =>
                        x.AmountPaid > 0m &&
                        x.AmountPaid < x.GrandTotal),

                    UnpaidPurchases = g.Count(x =>
                        x.AmountPaid <= 0m &&
                        x.AmountPaid < x.GrandTotal),

                    TotalQuantity = g.Sum(x =>
                        x.TotalQuantity),

                    SubTotal = g.Sum(x =>
                        x.SubTotal),

                    DiscountAmount = g.Sum(x =>
                        x.DiscountAmount),

                    VATAmount = g.Sum(x =>
                        x.VATAmount),

                    GrandTotal = g.Sum(x =>
                        x.GrandTotal),

                    AmountPaid = g.Sum(x =>
                        x.AmountPaid),

                    OutstandingGrandTotal = g.Sum(x =>
                        x.GrandTotal > x.AmountPaid
                            ? x.GrandTotal
                            : 0m),

                    OutstandingAmountPaid = g.Sum(x =>
                        x.GrandTotal > x.AmountPaid
                            ? x.AmountPaid
                            : 0m),

                    OverpaidGrandTotal = g.Sum(x =>
                        x.AmountPaid > x.GrandTotal
                            ? x.GrandTotal
                            : 0m),

                    OverpaidAmountPaid = g.Sum(x =>
                        x.AmountPaid > x.GrandTotal
                            ? x.AmountPaid
                            : 0m),

                    FirstPurchaseDate = g.Min(x =>
                        x.PurchaseDate),

                    LastPurchaseDate = g.Max(x =>
                        x.PurchaseDate)
                });

            // Include historical suppliers regardless of
            // their current active or deleted status.

            var suppliers = _context.Suppliers
                .AsNoTracking();

            if (request.SupplierId.HasValue)
            {
                suppliers = suppliers.Where(x =>
                    x.SupplierId ==
                    request.SupplierId.Value);
            }

            // Search supplier master data.

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search;

                suppliers = suppliers.Where(x =>
                    x.CompanyName.Contains(search) ||

                    (x.ContactPerson != null &&
                     x.ContactPerson.Contains(search)) ||

                    (x.Mobile != null &&
                     x.Mobile.Contains(search)) ||

                    (x.Email != null &&
                     x.Email.Contains(search)));
            }

            // Join suppliers with their purchase totals.

            var query =
                from supplier in suppliers

                join total in supplierTotals

                    on supplier.SupplierId
                    equals total.SupplierId

                select new
                {
                    supplier.SupplierId,
                    supplier.CompanyName,
                    supplier.ContactPerson,
                    supplier.Mobile,
                    supplier.Email,
                    supplier.IsActive,
                    supplier.IsDeleted,

                    total.TotalPurchases,
                    total.PaidPurchases,
                    total.PartiallyPaidPurchases,
                    total.UnpaidPurchases,
                    total.TotalQuantity,
                    total.SubTotal,
                    total.DiscountAmount,
                    total.VATAmount,
                    total.GrandTotal,
                    total.AmountPaid,
                    total.OutstandingGrandTotal,
                    total.OutstandingAmountPaid,
                    total.OverpaidGrandTotal,
                    total.OverpaidAmountPaid,
                    total.FirstPurchaseDate,
                    total.LastPurchaseDate
                };

            // Filter suppliers with outstanding purchases.

            if (request.OutstandingOnly)
            {
                query = query.Where(x =>
                    x.OutstandingGrandTotal >
                    x.OutstandingAmountPaid);
            }

            var rows = await query
                .ToListAsync(cancellationToken);

            // Perform monetary subtraction in C#.

            var reportItems = rows.Select(x =>
                new SupplierReportItemResponse
                {
                    SupplierId = x.SupplierId,

                    CompanyName = x.CompanyName,

                    ContactPerson = x.ContactPerson,

                    Mobile = x.Mobile,

                    Email = x.Email,

                    IsActive = x.IsActive,

                    IsDeleted = x.IsDeleted,

                    CurrencyCode = "OMR",

                    TotalPurchases = x.TotalPurchases,

                    PaidPurchases = x.PaidPurchases,

                    PartiallyPaidPurchases =
                        x.PartiallyPaidPurchases,

                    UnpaidPurchases = x.UnpaidPurchases,

                    TotalQuantity = x.TotalQuantity,

                    SubTotal = x.SubTotal,

                    DiscountAmount = x.DiscountAmount,

                    VATAmount = x.VATAmount,

                    GrandTotal = x.GrandTotal,

                    AmountPaid = x.AmountPaid,

                    OutstandingBalance =
                        x.OutstandingGrandTotal -
                        x.OutstandingAmountPaid,

                    OverpaidAmount =
                        x.OverpaidAmountPaid -
                        x.OverpaidGrandTotal,

                    FirstPurchaseDate =
                        x.FirstPurchaseDate,

                    LastPurchaseDate =
                        x.LastPurchaseDate
                })
                .ToList();

            // Summary across all matching suppliers.

            var summary = new SupplierReportSummaryResponse
            {
                TotalSuppliers = reportItems.Count,

                SuppliersWithOutstanding =
                    reportItems.Count(x =>
                        x.OutstandingBalance > 0m),

                TotalPurchases =
                    reportItems.Sum(x => x.TotalPurchases),

                PaidPurchases =
                    reportItems.Sum(x => x.PaidPurchases),

                PartiallyPaidPurchases =
                    reportItems.Sum(x =>
                        x.PartiallyPaidPurchases),

                UnpaidPurchases =
                    reportItems.Sum(x => x.UnpaidPurchases),

                TotalQuantity =
                    reportItems.Sum(x => x.TotalQuantity),

                SubTotal =
                    reportItems.Sum(x => x.SubTotal),

                DiscountAmount =
                    reportItems.Sum(x => x.DiscountAmount),

                VATAmount =
                    reportItems.Sum(x => x.VATAmount),

                GrandTotal =
                    reportItems.Sum(x => x.GrandTotal),

                AmountPaid =
                    reportItems.Sum(x => x.AmountPaid),

                OutstandingBalance =
                    reportItems.Sum(x =>
                        x.OutstandingBalance),

                OverpaidAmount =
                    reportItems.Sum(x => x.OverpaidAmount)
            };

            // Apply sorting.

            var orderedItems = request.SortBy switch
            {
                "PurchaseAmount" =>
                    reportItems.OrderByDescending(x =>
                        x.NetPurchaseAmount),

                "Outstanding" =>
                    reportItems.OrderByDescending(x =>
                        x.OutstandingBalance),

                "Transactions" =>
                    reportItems.OrderByDescending(x =>
                        x.TotalPurchases),

                "Name" =>
                    reportItems.OrderBy(x =>
                        x.CompanyName,
                        StringComparer.OrdinalIgnoreCase),

                _ => throw new ArgumentException(
                    "Invalid supplier report sort option.")
            };

            var items = orderedItems
                .ThenBy(x =>
                    x.CompanyName,
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.SupplierId)
                .Skip(
                    (request.Page - 1) *
                    request.PageSize)
                .Take(request.PageSize)
                .ToList();

            return new ReportPagedResponse<
                SupplierReportItemResponse,
                SupplierReportSummaryResponse>
            {
                FromDate = request.FromDate,

                ToDate = request.ToDate,

                CurrencyCode = "OMR",

                GeneratedAtUtc = DateTime.UtcNow,

                Summary = summary,

                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = summary.TotalSuppliers
            };

        }, cancellationToken);
    }

    // =====================================================
    // EXPENSE REPORT QUERY
    // =====================================================

    private IQueryable<ExpenseReportItemResponse>
        BuildExpenseReportQuery(
            ExpenseReportRequest request)
    {
        var (startDate, endDateExclusive) =
            ReportValidation.GetDateBounds(
                request.FromDate!.Value,
                request.ToDate!.Value);

        var expenses = _context.Expenses
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.ExpenseDate >= startDate &&
                x.ExpenseDate < endDateExclusive);

        // Expense category filter

        if (request.ExpenseCategoryId.HasValue)
        {
            expenses = expenses.Where(x =>
                x.ExpenseCategoryId ==
                request.ExpenseCategoryId.Value);
        }

        // Payment method filter

        if (!string.IsNullOrWhiteSpace(
            request.PaymentMethod))
        {
            var paymentMethod = request.PaymentMethod;

            expenses = expenses.Where(x =>
                x.PaymentMethod == paymentMethod);
        }

        // Recoverable VAT filter

        if (request.RecoverableVATOnly)
        {
            expenses = expenses.Where(x =>
                x.RecoverableVATAmount > 0m);
        }

        // Search filter

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;

            expenses = expenses.Where(x =>
                x.Description.Contains(search) ||

                (x.ReferenceNumber != null &&
                 x.ReferenceNumber.Contains(search)) ||

                (x.Notes != null &&
                 x.Notes.Contains(search)) ||

                (x.ExpenseCategory != null &&
                 x.ExpenseCategory.CategoryName
                     .Contains(search)));
        }

        return expenses.Select(x =>
            new ExpenseReportItemResponse
            {
                ExpenseId = x.ExpenseId,

                ExpenseCategoryId =
                    x.ExpenseCategoryId,

                CategoryName =
                    x.ExpenseCategory != null
                        ? x.ExpenseCategory.CategoryName
                        : string.Empty,

                ExpenseDate = x.ExpenseDate,

                Description = x.Description,

                CurrencyCode = x.CurrencyCode,

                Amount = x.Amount,

                VATRate = x.VATRate,

                VATAmount = x.VATAmount,

                RecoverableVATAmount =
                    x.RecoverableVATAmount,

                TotalAmount = x.TotalAmount,

                PaymentMethod = x.PaymentMethod,

                ReferenceNumber = x.ReferenceNumber,

                Notes = x.Notes,

                CreatedAt = x.CreatedAt
            });
    }

    // =====================================================
    // GET EXPENSE REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        ExpenseReportItemResponse,
        ExpenseReportSummaryResponse>>
        GetExpenseReportAsync(
            ExpenseReportRequest request,
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            var query = BuildExpenseReportQuery(request);

            var summary =
                await BuildExpenseReportSummaryAsync(
                    query,
                    cancellationToken);

            var orderedQuery = request.SortBy switch
            {
                "Date" =>
                    query.OrderByDescending(x =>
                        x.ExpenseDate),

                "Amount" =>
                    query.OrderByDescending(x =>
                        x.TotalAmount),

                "RecognizedExpense" =>
                    query.OrderByDescending(x =>
                        x.Amount +
                        x.VATAmount -
                        x.RecoverableVATAmount),

                "Category" =>
                    query.OrderBy(x =>
                        x.CategoryName),

                _ => throw new ArgumentException(
                    "Invalid expense report sort option.")
            };

            var items = await orderedQuery
                .ThenByDescending(x => x.ExpenseDate)
                .ThenByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.ExpenseId)
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);

            return new ReportPagedResponse<
                ExpenseReportItemResponse,
                ExpenseReportSummaryResponse>
            {
                FromDate = request.FromDate,
                ToDate = request.ToDate,
                CurrencyCode = "OMR",
                GeneratedAtUtc = DateTime.UtcNow,
                Summary = summary,
                Items = items,
                Page = request.Page,
                PageSize = request.PageSize,
                TotalCount = summary.TotalExpenses
            };

        }, cancellationToken);
    }

    // =====================================================
    // EXPENSE REPORT SUMMARY
    // =====================================================

    private async Task<ExpenseReportSummaryResponse>
        BuildExpenseReportSummaryAsync(
            IQueryable<ExpenseReportItemResponse> query,
            CancellationToken cancellationToken)
    {
        // Group expenses by category.

        var categoryBreakdown = await query
            .GroupBy(x => new
            {
                x.ExpenseCategoryId,
                x.CategoryName
            })
            .Select(g =>
                new ExpenseCategoryBreakdownResponse
                {
                    ExpenseCategoryId =
                        g.Key.ExpenseCategoryId,

                    CategoryName =
                        g.Key.CategoryName,

                    TotalExpenses =
                        g.Count(),

                    Amount =
                        g.Sum(x => x.Amount),

                    VATAmount =
                        g.Sum(x => x.VATAmount),

                    RecoverableVATAmount =
                        g.Sum(x =>
                            x.RecoverableVATAmount),

                    TotalPaidAmount =
                        g.Sum(x => x.TotalAmount)
                })
            .ToListAsync(cancellationToken);

        // Group expenses by payment method.

        var paymentBreakdown = await query
            .GroupBy(x => x.PaymentMethod)
            .Select(g =>
                new ExpensePaymentBreakdownResponse
                {
                    PaymentMethod = g.Key,

                    TotalExpenses = g.Count(),

                    TotalPaidAmount =
                        g.Sum(x => x.TotalAmount)
                })
            .ToListAsync(cancellationToken);

        // Perform final financial calculations in C#.

        return new ExpenseReportSummaryResponse
        {
            TotalExpenses =
                categoryBreakdown.Sum(x =>
                    x.TotalExpenses),

            TotalCategories =
                categoryBreakdown.Count,

            TotalExpenseAmount =
                categoryBreakdown.Sum(x =>
                    x.Amount),

            TotalVATAmount =
                categoryBreakdown.Sum(x =>
                    x.VATAmount),

            TotalRecoverableVATAmount =
                categoryBreakdown.Sum(x =>
                    x.RecoverableVATAmount),

            TotalPaidAmount =
                categoryBreakdown.Sum(x =>
                    x.TotalPaidAmount),

            CategoryBreakdown =
                categoryBreakdown
                    .OrderByDescending(x =>
                        x.RecognizedExpenseAmount)
                    .ThenBy(x => x.CategoryName)
                    .ThenBy(x => x.ExpenseCategoryId)
                    .ToList(),

            PaymentBreakdown =
                paymentBreakdown
                    .OrderByDescending(x =>
                        x.TotalPaidAmount)
                    .ThenBy(x => x.PaymentMethod)
                    .ToList()
        };
    }

    // =====================================================
    // PRODUCT PERFORMANCE REPORT QUERY
    // =====================================================

    private IQueryable<ProductPerformanceReportItemResponse>
        BuildProductPerformanceReportQuery(
            ProductPerformanceReportRequest request)
    {
        var (startDate, endDateExclusive) =
            ReportValidation.GetDateBounds(
                request.FromDate!.Value,
                request.ToDate!.Value);

        // Only completed, non-deleted sales.

        var sales = _context.Sales
            .AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == "Completed" &&
                x.SaleDate >= startDate &&
                x.SaleDate < endDateExclusive);

        // Include historical products even if they
        // are currently inactive or soft-deleted.

        var products = _context.Products
            .AsNoTracking();

        // Product filter

        if (request.ProductId.HasValue)
        {
            products = products.Where(x =>
                x.ProductId ==
                request.ProductId.Value);
        }

        // Category filter

        if (request.CategoryId.HasValue)
        {
            products = products.Where(x =>
                x.CategoryId ==
                request.CategoryId.Value);
        }

        // Brand filter

        if (!string.IsNullOrWhiteSpace(request.Brand))
        {
            var brand = request.Brand;

            products = products.Where(x =>
                x.Brand != null &&
                x.Brand == brand);
        }

        // Search filter

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;

            products = products.Where(x =>
                x.ProductCode.Contains(search) ||

                x.ProductName.Contains(search) ||

                (x.Brand != null &&
                 x.Brand.Contains(search)) ||

                (x.Category != null &&
                 x.Category.CategoryName
                     .Contains(search)) ||

                x.ProductBarcodes.Any(b =>
                    b.Barcode.Contains(search)));
        }

        // Match individual sale items with their
        // completed sale and selected product.

        var saleLines =
            from item in _context.SaleItems.AsNoTracking()

            join sale in sales

                on item.SaleId equals sale.SaleId

            join product in products

                on item.ProductId equals product.ProductId

            select new
            {
                item.ProductId,
                item.SaleId,
                sale.SaleDate,
                item.Quantity,
                item.UnitSellingPrice,
                item.DiscountAmount,
                item.VATAmount,
                item.CostOfGoodsSold
            };

        // Aggregate historical sales performance
        // independently for each product.

        var performanceTotals = saleLines
            .GroupBy(x => x.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,

                TotalSales = g
                    .Select(x => x.SaleId)
                    .Distinct()
                    .Count(),

                QuantitySold = g.Sum(x =>
                    (long)x.Quantity),

                SubTotal = g.Sum(x =>
                    x.Quantity *
                    x.UnitSellingPrice),

                DiscountAmount = g.Sum(x =>
                    x.DiscountAmount),

                VATAmount = g.Sum(x =>
                    x.VATAmount),

                CostOfGoodsSold = g.Sum(x =>
                    x.CostOfGoodsSold),

                FirstSaleDate = g.Min(x =>
                    x.SaleDate),

                LastSaleDate = g.Max(x =>
                    x.SaleDate)
            });

        // Current FIFO inventory value.
        // Do not join raw inventory lots directly
        // with sale items.

        var inventoryTotals = _context.InventoryLots
            .AsNoTracking()
            .Where(x =>
                !x.IsExhausted &&
                x.RemainingQuantity > 0)
            .GroupBy(x => x.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,

                InventoryValue = g.Sum(x =>
                    x.RemainingQuantity *
                    x.UnitCost)
            });

        // Combine historical performance and
        // current inventory information.

        var query =
            from product in products

            join performance in performanceTotals

                on product.ProductId
                equals performance.ProductId

            join balance in _context.StockBalances
                .AsNoTracking()

                on product.ProductId
                equals balance.ProductId

                into balanceGroup

            from balance in balanceGroup
                .DefaultIfEmpty()

            join inventory in inventoryTotals

                on product.ProductId
                equals inventory.ProductId

                into inventoryGroup

            from inventory in inventoryGroup
                .DefaultIfEmpty()

            select new ProductPerformanceReportItemResponse
            {
                ProductId = product.ProductId,

                ProductCode = product.ProductCode,

                ProductName = product.ProductName,

                CategoryId = product.CategoryId,

                CategoryName =
                    product.Category != null
                        ? product.Category.CategoryName
                        : null,

                Brand = product.Brand,

                Unit = product.Unit,

                IsActive = product.IsActive,

                IsDeleted = product.IsDeleted,

                CurrencyCode = "OMR",

                TotalSales =
                    performance.TotalSales,

                QuantitySold =
                    performance.QuantitySold,

                SubTotal =
                    performance.SubTotal,

                DiscountAmount =
                    performance.DiscountAmount,

                VATAmount =
                    performance.VATAmount,

                CostOfGoodsSold =
                    performance.CostOfGoodsSold,

                CurrentSellingPrice =
                    product.SellingPrice,

                CurrentAvailableStock =
                    balance == null
                        ? 0
                        : balance.QuantityOnHand,

                CurrentInventoryValue =
                    (decimal?)inventory.InventoryValue
                    ?? 0m,

                MinimumStock =
                    product.MinimumStock,

                RestockLevel =
                    product.RestockLevel,

                FirstSaleDate =
                    performance.FirstSaleDate,

                LastSaleDate =
                    performance.LastSaleDate
            };

        return query;
    }

    // =====================================================
    // GET PRODUCT PERFORMANCE REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        ProductPerformanceReportItemResponse,
        ProductPerformanceReportSummaryResponse>>
        GetProductPerformanceReportAsync(
            ProductPerformanceReportRequest request,
            CancellationToken cancellationToken = default)
    {
        return ReadConsistentlyAsync(async () =>
        {
            var query =
                BuildProductPerformanceReportQuery(
                    request);

            // Load grouped product records,
            // not individual sale items.

            var reportItems = await query
                .ToListAsync(cancellationToken);

            // Apply loss-making filter in C# to
            // preserve aggregated monetary precision.

            if (request.LossMakingOnly)
            {
                reportItems = reportItems
                    .Where(x => x.GrossProfit < 0m)
                    .ToList();
            }

            // Summary before pagination.

            var summary =
                new ProductPerformanceReportSummaryResponse
                {
                    TotalProducts =
                        reportItems.Count,

                    ProfitableProducts =
                        reportItems.Count(x =>
                            x.GrossProfit > 0m),

                    LossMakingProducts =
                        reportItems.Count(x =>
                            x.GrossProfit < 0m),

                    BreakEvenProducts =
                        reportItems.Count(x =>
                            x.GrossProfit == 0m),

                    TotalProductInvoiceOccurrences =
                        reportItems.Sum(x =>
                            (long)x.TotalSales),

                    TotalQuantitySold =
                        reportItems.Sum(x =>
                            x.QuantitySold),

                    SubTotal =
                        reportItems.Sum(x =>
                            x.SubTotal),

                    DiscountAmount =
                        reportItems.Sum(x =>
                            x.DiscountAmount),

                    VATAmount =
                        reportItems.Sum(x =>
                            x.VATAmount),

                    CostOfGoodsSold =
                        reportItems.Sum(x =>
                            x.CostOfGoodsSold),

                    TotalCurrentAvailableStock =
                        reportItems.Sum(x =>
                            (long)x.CurrentAvailableStock),

                    TotalCurrentInventoryValue =
                        reportItems.Sum(x =>
                            x.CurrentInventoryValue)
                };

            // Sort using exact C# decimal values.

            var orderedItems = request.SortBy switch
            {
                "Revenue" =>
                    reportItems.OrderByDescending(x =>
                        x.NetSalesRevenue),

                "Profit" =>
                    reportItems.OrderByDescending(x =>
                        x.GrossProfit),

                "Margin" =>
                    reportItems
                        .OrderByDescending(x =>
                            x.GrossProfitMargin.HasValue)
                        .ThenByDescending(x =>
                            x.NetSalesRevenue > 0m
                                ? (decimal?)(
                                    x.GrossProfit /
                                    x.NetSalesRevenue)
                                : null),

                "Quantity" =>
                    reportItems.OrderByDescending(x =>
                        x.QuantitySold),

                "Transactions" =>
                    reportItems.OrderByDescending(x =>
                        x.TotalSales),

                "Name" =>
                    reportItems.OrderBy(x =>
                        x.ProductName,
                        StringComparer.OrdinalIgnoreCase),

                _ => throw new ArgumentException(
                    "Invalid product performance " +
                    "report sort option.")
            };

            var items = orderedItems
                .ThenBy(x =>
                    x.ProductName,
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.ProductId)
                .Skip(
                    (request.Page - 1) *
                    request.PageSize)
                .Take(request.PageSize)
                .ToList();

            return new ReportPagedResponse<
                ProductPerformanceReportItemResponse,
                ProductPerformanceReportSummaryResponse>
            {
                FromDate = request.FromDate,

                ToDate = request.ToDate,

                CurrencyCode = "OMR",

                GeneratedAtUtc = DateTime.UtcNow,

                Summary = summary,

                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = summary.TotalProducts
            };

        }, cancellationToken);
    }
}