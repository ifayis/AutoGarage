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
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Application.Features.Finance;
using AutoGarage.Application.Features.Receivables;
using AutoGarage.Application.Features.Payables;
using AutoGarage.Application.Features.Reports.Financial;

namespace AutoGarage.Application.Features.Reports;

public sealed class ReportService : IReportService
{
    private readonly IReportRepository _repository;
    private readonly IFinanceService _financeService;
    private readonly IReceivableService _receivableService;
    private readonly IPayableService _payableService;

    public ReportService(
        IReportRepository repository,
        IFinanceService financeService,
        IReceivableService receivableService,
        IPayableService payableService)
    {
        _repository = repository;
        _financeService = financeService;
        _receivableService = receivableService;
        _payableService = payableService;
    }
    // =====================================================
    // SALES REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        SalesReportItemResponse,
        SalesReportSummaryResponse>>
        GetSalesReportAsync(
            SalesReportRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fromDate, toDate) =
            ReportValidation.ValidateDateRange(
                request.FromDate,
                request.ToDate);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var customerId =
            ReportValidation.ValidateOptionalId(
                request.CustomerId,
                nameof(request.CustomerId));

        var productId =
            ReportValidation.ValidateOptionalId(
                request.ProductId,
                nameof(request.ProductId));

        var paymentStatus =
            ReportValidation.NormalizePaymentStatus(
                request.PaymentStatus);

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        if (customerId.HasValue &&
            request.UnassignedCustomerOnly)
        {
            throw new ArgumentException(
                "CustomerId and UnassignedCustomerOnly " +
                "cannot be used together.");
        }

        var normalizedRequest =
            new SalesReportRequest
            {
                FromDate = fromDate,
                ToDate = toDate,
                CustomerId = customerId,
                ProductId = productId,
                PaymentStatus = paymentStatus,
                UnassignedCustomerOnly =
                    request.UnassignedCustomerOnly,
                Search = search,
                Page = page,
                PageSize = pageSize
            };

        return _repository.GetSalesReportAsync(
            normalizedRequest,
            cancellationToken);
    }

    // =====================================================
    // PURCHASE REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        PurchaseReportItemResponse,
        PurchaseReportSummaryResponse>>
        GetPurchaseReportAsync(
            PurchaseReportRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fromDate, toDate) =
            ReportValidation.ValidateDateRange(
                request.FromDate,
                request.ToDate);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var supplierId =
            ReportValidation.ValidateOptionalId(
                request.SupplierId,
                nameof(request.SupplierId));

        var productId =
            ReportValidation.ValidateOptionalId(
                request.ProductId,
                nameof(request.ProductId));

        var paymentStatus =
            ReportValidation.NormalizePaymentStatus(
                request.PaymentStatus);

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        var normalizedRequest =
            new PurchaseReportRequest
            {
                FromDate = fromDate,
                ToDate = toDate,
                SupplierId = supplierId,
                ProductId = productId,
                PaymentStatus = paymentStatus,
                Search = search,
                Page = page,
                PageSize = pageSize
            };

        return _repository.GetPurchaseReportAsync(
            normalizedRequest,
            cancellationToken);
    }

    // =====================================================
    // INVENTORY REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        InventoryReportItemResponse,
        InventoryReportSummaryResponse>>
        GetInventoryReportAsync(
            InventoryReportRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var categoryId =
            ReportValidation.ValidateOptionalId(
                request.CategoryId,
                nameof(request.CategoryId));

        var productId =
            ReportValidation.ValidateOptionalId(
                request.ProductId,
                nameof(request.ProductId));

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        var brand =
            ReportValidation.NormalizeSearch(
                request.Brand);

        var stockStatus =
            ReportValidation.NormalizeStockStatus(
                request.StockStatus);

        if (request.LowStockOnly &&
            stockStatus == "InStock")
        {
            throw new ArgumentException(
                "LowStockOnly cannot be combined " +
                "with InStock status.");
        }

        var sortBy =
            string.IsNullOrWhiteSpace(request.SortBy)
                ? "StockStatus"
                : request.SortBy.Trim()
                    .ToUpperInvariant() switch
                {
                    "STOCKSTATUS" => "StockStatus",

                    "PRODUCTNAME" => "ProductName",

                    "QUANTITY" => "Quantity",

                    "INVENTORYVALUE" => "InventoryValue",

                    _ => throw new ArgumentException(
                        "SortBy must be StockStatus, " +
                        "ProductName, Quantity or " +
                        "InventoryValue.")
                };

        var normalizedRequest =
            new InventoryReportRequest
            {
                CategoryId = categoryId,
                ProductId = productId,
                Brand = brand,
                StockStatus = stockStatus,
                LowStockOnly = request.LowStockOnly,
                SortBy = sortBy,
                Search = search,
                Page = page,
                PageSize = pageSize
            };

        return _repository.GetInventoryReportAsync(
            normalizedRequest,
            cancellationToken);
    }

    // =====================================================
    // STOCK MOVEMENT REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        StockMovementReportItemResponse,
        StockMovementReportSummaryResponse>>
        GetStockMovementReportAsync(
            StockMovementReportRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fromDate, toDate) =
            ReportValidation.ValidateDateRange(
                request.FromDate,
                request.ToDate);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var productId =
            ReportValidation.ValidateOptionalId(
                request.ProductId,
                nameof(request.ProductId));

        var categoryId =
            ReportValidation.ValidateOptionalId(
                request.CategoryId,
                nameof(request.CategoryId));

        var inventoryLotId =
            ReportValidation.ValidateOptionalId(
                request.InventoryLotId,
                nameof(request.InventoryLotId));

        var referenceId =
            ReportValidation.ValidateOptionalId(
                request.ReferenceId,
                nameof(request.ReferenceId));

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        var movementType =
            ReportValidation.NormalizeSearch(
                request.MovementType);

        var referenceType =
            ReportValidation.NormalizeSearch(
                request.ReferenceType);

        string? direction = null;

        if (!string.IsNullOrWhiteSpace(request.Direction))
        {
            direction = request.Direction.Trim()
                .ToUpperInvariant() switch
            {
                "IN" => "In",

                "OUT" => "Out",

                _ => throw new ArgumentException(
                    "Direction must be In or Out.")
            };
        }

        var normalizedRequest =
            new StockMovementReportRequest
            {
                FromDate = fromDate,
                ToDate = toDate,
                ProductId = productId,
                CategoryId = categoryId,
                InventoryLotId = inventoryLotId,
                MovementType = movementType,
                ReferenceType = referenceType,
                ReferenceId = referenceId,
                Direction = direction,
                Search = search,
                Page = page,
                PageSize = pageSize
            };

        return _repository.GetStockMovementReportAsync(
            normalizedRequest,
            cancellationToken);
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
        ArgumentNullException.ThrowIfNull(request);

        var (fromDate, toDate) =
            ReportValidation.ValidateDateRange(
                request.FromDate,
                request.ToDate);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var customerId =
            ReportValidation.ValidateOptionalId(
                request.CustomerId,
                nameof(request.CustomerId));

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        var sortBy =
            string.IsNullOrWhiteSpace(request.SortBy)

                ? "Revenue"

                : request.SortBy.Trim()
                    .ToUpperInvariant() switch
                {
                    "REVENUE" => "Revenue",

                    "PROFIT" => "Profit",

                    "OUTSTANDING" => "Outstanding",

                    "TRANSACTIONS" => "Transactions",

                    "NAME" => "Name",

                    _ => throw new ArgumentException(
                        "SortBy must be Revenue, Profit, " +
                        "Outstanding, Transactions or Name.")
                };

        var normalizedRequest =
            new CustomerReportRequest
            {
                FromDate = fromDate,

                ToDate = toDate,

                CustomerId = customerId,

                OutstandingOnly =
                    request.OutstandingOnly,

                SortBy = sortBy,

                Search = search,

                Page = page,

                PageSize = pageSize
            };

        return _repository.GetCustomerReportAsync(
            normalizedRequest,
            cancellationToken);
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
        ArgumentNullException.ThrowIfNull(request);

        var (fromDate, toDate) =
            ReportValidation.ValidateDateRange(
                request.FromDate,
                request.ToDate);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var supplierId =
            ReportValidation.ValidateOptionalId(
                request.SupplierId,
                nameof(request.SupplierId));

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        var sortBy =
            string.IsNullOrWhiteSpace(request.SortBy)

                ? "PurchaseAmount"

                : request.SortBy.Trim()
                    .ToUpperInvariant() switch
                {
                    "PURCHASEAMOUNT" => "PurchaseAmount",

                    "OUTSTANDING" => "Outstanding",

                    "TRANSACTIONS" => "Transactions",

                    "NAME" => "Name",

                    _ => throw new ArgumentException(
                        "SortBy must be PurchaseAmount, " +
                        "Outstanding, Transactions or Name.")
                };

        var normalizedRequest =
            new SupplierReportRequest
            {
                FromDate = fromDate,

                ToDate = toDate,

                SupplierId = supplierId,

                OutstandingOnly =
                    request.OutstandingOnly,

                SortBy = sortBy,

                Search = search,

                Page = page,

                PageSize = pageSize
            };

        return _repository.GetSupplierReportAsync(
            normalizedRequest,
            cancellationToken);
    }

    // =====================================================
    // EXPENSE REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        ExpenseReportItemResponse,
        ExpenseReportSummaryResponse>>
        GetExpenseReportAsync(
            ExpenseReportRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fromDate, toDate) =
            ReportValidation.ValidateDateRange(
                request.FromDate,
                request.ToDate);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var expenseCategoryId =
            ReportValidation.ValidateOptionalId(
                request.ExpenseCategoryId,
                nameof(request.ExpenseCategoryId));

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        var paymentMethod =
            ReportValidation.NormalizePaymentMethod(
                request.PaymentMethod);

        var sortBy =
            string.IsNullOrWhiteSpace(request.SortBy)
                ? "Date"
                : request.SortBy.Trim()
                    .ToUpperInvariant() switch
                {
                    "DATE" => "Date",

                    "AMOUNT" => "Amount",

                    "RECOGNIZEDEXPENSE" =>
                        "RecognizedExpense",

                    "CATEGORY" => "Category",

                    _ => throw new ArgumentException(
                        "SortBy must be Date, Amount, " +
                        "RecognizedExpense or Category.")
                };

        var normalizedRequest =
            new ExpenseReportRequest
            {
                FromDate = fromDate,
                ToDate = toDate,
                ExpenseCategoryId = expenseCategoryId,
                PaymentMethod = paymentMethod,
                RecoverableVATOnly = request.RecoverableVATOnly,
                SortBy = sortBy,
                Search = search,
                Page = page,
                PageSize = pageSize
            };

        return _repository.GetExpenseReportAsync(
            normalizedRequest,
            cancellationToken);
    }

    // =====================================================
    // PRODUCT PERFORMANCE REPORT
    // =====================================================

    public Task<ReportPagedResponse<
        ProductPerformanceReportItemResponse,
        ProductPerformanceReportSummaryResponse>>
        GetProductPerformanceReportAsync(
            ProductPerformanceReportRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (fromDate, toDate) =
            ReportValidation.ValidateDateRange(
                request.FromDate,
                request.ToDate);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var productId =
            ReportValidation.ValidateOptionalId(
                request.ProductId,
                nameof(request.ProductId));

        var categoryId =
            ReportValidation.ValidateOptionalId(
                request.CategoryId,
                nameof(request.CategoryId));

        var brand =
            ReportValidation.NormalizeSearch(
                request.Brand);

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        var sortBy =
            string.IsNullOrWhiteSpace(request.SortBy)
                ? "Revenue"
                : request.SortBy.Trim()
                    .ToUpperInvariant() switch
                {
                    "REVENUE" => "Revenue",

                    "PROFIT" => "Profit",

                    "MARGIN" => "Margin",

                    "QUANTITY" => "Quantity",

                    "TRANSACTIONS" => "Transactions",

                    "NAME" => "Name",

                    _ => throw new ArgumentException(
                        "SortBy must be Revenue, Profit, " +
                        "Margin, Quantity, Transactions " +
                        "or Name.")
                };

        var normalizedRequest =
            new ProductPerformanceReportRequest
            {
                FromDate = fromDate,
                ToDate = toDate,
                ProductId = productId,
                CategoryId = categoryId,
                Brand = brand,
                LossMakingOnly = request.LossMakingOnly,
                SortBy = sortBy,
                Search = search,
                Page = page,
                PageSize = pageSize
            };

        return _repository.GetProductPerformanceReportAsync(
            normalizedRequest,
            cancellationToken);
    }

    // =====================================================
    // PROFIT AND LOSS REPORT
    // =====================================================

    public Task<ProfitLossResponse>
        GetProfitLossReportAsync(
            ReportDateRangeRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var financeRequest =
            ReportValidation.ToFinanceRequest(
                request.FromDate,
                request.ToDate);

        return _financeService.GetProfitLossAsync(
            financeRequest,
            cancellationToken);
    }

    // =====================================================
    // CASH FLOW REPORT
    // =====================================================

    public Task<CashFlowResponse>
        GetCashFlowReportAsync(
            ReportDateRangeRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var financeRequest =
            ReportValidation.ToFinanceRequest(
                request.FromDate,
                request.ToDate);

        return _financeService.GetCashFlowAsync(
            financeRequest,
            cancellationToken);
    }

    // =====================================================
    // VAT REPORT
    // =====================================================

    public Task<VatSummaryResponse>
        GetVatReportAsync(
            ReportDateRangeRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var financeRequest =
            ReportValidation.ToFinanceRequest(
                request.FromDate,
                request.ToDate);

        return _financeService.GetVatSummaryAsync(
            financeRequest,
            cancellationToken);
    }

    // =====================================================
    // RECEIVABLES REPORT
    // =====================================================

    public Task<ReceivablePagedResponse<
        CustomerReceivableResponse>>
        GetReceivablesReportAsync(
            OutstandingReportRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        return _receivableService.GetAllAsync(
            search,
            request.OutstandingOnly,
            page,
            pageSize,
            cancellationToken);
    }

    // =====================================================
    // PAYABLES REPORT
    // =====================================================

    public Task<PayablePagedResponse<
        SupplierPayableResponse>>
        GetPayablesReportAsync(
            OutstandingReportRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (page, pageSize) =
            ReportValidation.NormalizePagination(
                request.Page,
                request.PageSize);

        var search =
            ReportValidation.NormalizeSearch(
                request.Search);

        return _payableService.GetAllAsync(
            search,
            request.OutstandingOnly,
            page,
            pageSize,
            cancellationToken);
    }
}