using AutoGarage.Application.Features.Reports.Common;
using AutoGarage.Application.Features.Reports.Customers;
using AutoGarage.Application.Features.Reports.Expenses;
using AutoGarage.Application.Features.Reports.Inventory;
using AutoGarage.Application.Features.Reports.ProductPerformance;
using AutoGarage.Application.Features.Reports.Purchases;
using AutoGarage.Application.Features.Reports.Sales;
using AutoGarage.Application.Features.Reports.StockMovements;
using AutoGarage.Application.Features.Reports.Suppliers;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IReportRepository
{
    Task<ReportPagedResponse<
        SalesReportItemResponse,
        SalesReportSummaryResponse>>
        GetSalesReportAsync(
            SalesReportRequest request,
            CancellationToken cancellationToken = default);

    Task<ReportPagedResponse<
        PurchaseReportItemResponse,
        PurchaseReportSummaryResponse>>
        GetPurchaseReportAsync(
            PurchaseReportRequest request,
            CancellationToken cancellationToken = default);

    Task<ReportPagedResponse<
        InventoryReportItemResponse,
        InventoryReportSummaryResponse>>
        GetInventoryReportAsync(
            InventoryReportRequest request,
            CancellationToken cancellationToken = default);

    Task<ReportPagedResponse<
        StockMovementReportItemResponse,
        StockMovementReportSummaryResponse>>
        GetStockMovementReportAsync(
            StockMovementReportRequest request,
            CancellationToken cancellationToken = default);

    Task<ReportPagedResponse<
        CustomerReportItemResponse,
        CustomerReportSummaryResponse>>
        GetCustomerReportAsync(
            CustomerReportRequest request,
            CancellationToken cancellationToken = default);

    Task<ReportPagedResponse<
        SupplierReportItemResponse,
        SupplierReportSummaryResponse>>
        GetSupplierReportAsync(
            SupplierReportRequest request,
            CancellationToken cancellationToken = default);

    Task<ReportPagedResponse<
        ExpenseReportItemResponse,
        ExpenseReportSummaryResponse>>
    GetExpenseReportAsync(
        ExpenseReportRequest request,
        CancellationToken cancellationToken = default);

    Task<ReportPagedResponse<
        ProductPerformanceReportItemResponse,
        ProductPerformanceReportSummaryResponse>>
        GetProductPerformanceReportAsync(
            ProductPerformanceReportRequest request,
            CancellationToken cancellationToken = default);
}