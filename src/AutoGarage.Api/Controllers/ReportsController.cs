using AutoGarage.Application.Features.Reports.Common;
using AutoGarage.Application.Features.Reports.Customers;
using AutoGarage.Application.Features.Reports.Expenses;
using AutoGarage.Application.Features.Reports.Export;
using AutoGarage.Application.Features.Reports.Financial;
using AutoGarage.Application.Features.Reports.Inventory;
using AutoGarage.Application.Features.Reports.ProductPerformance;
using AutoGarage.Application.Features.Reports.Purchases;
using AutoGarage.Application.Features.Reports.Sales;
using AutoGarage.Application.Features.Reports.StockMovements;
using AutoGarage.Application.Features.Reports.Suppliers;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;
    private readonly IReportExportService _reportExportService;

    public ReportsController(
        IReportService reportService,
        IReportExportService reportExportService)
    {
        _reportService = reportService;
        _reportExportService = reportExportService;
    }

    [HttpGet("sales")]
    public async Task<IActionResult> GetSalesReport(
        [FromQuery] SalesReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService.GetSalesReportAsync(
                    request,
                    cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }


    [HttpGet("purchases")]
    public async Task<IActionResult> GetPurchaseReport(
        [FromQuery] PurchaseReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService.GetPurchaseReportAsync(
                    request,
                    cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }


    [HttpGet("inventory")]
    public async Task<IActionResult> GetInventoryReport(
        [FromQuery] InventoryReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService.GetInventoryReportAsync(
                    request,
                    cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    [HttpGet("stock-movements")]
    public async Task<IActionResult> GetStockMovementReport(
        [FromQuery] StockMovementReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService
                    .GetStockMovementReportAsync(
                        request,
                        cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }


    [HttpGet("customers")]
    public async Task<IActionResult> GetCustomerReport(
        [FromQuery] CustomerReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService.GetCustomerReportAsync(
                    request,
                    cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }


    [HttpGet("suppliers")]
    public async Task<IActionResult> GetSupplierReport(
        [FromQuery] SupplierReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService.GetSupplierReportAsync(
                    request,
                    cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }


    [HttpGet("expenses")]
    public async Task<IActionResult> GetExpenseReport(
        [FromQuery] ExpenseReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService.GetExpenseReportAsync(
                    request,
                    cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }


    [HttpGet("product-performance")]
    public async Task<IActionResult>
        GetProductPerformanceReport(
            [FromQuery] ProductPerformanceReportRequest request,
            CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService
                    .GetProductPerformanceReportAsync(
                        request,
                        cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    [HttpGet("profit-loss")]
    public async Task<IActionResult> GetProfitLossReport(
        [FromQuery] ReportDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService
                    .GetProfitLossReportAsync(
                        request,
                        cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    [HttpGet("cash-flow")]
    public async Task<IActionResult> GetCashFlowReport(
        [FromQuery] ReportDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService
                    .GetCashFlowReportAsync(
                        request,
                        cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    [HttpGet("vat")]
    public async Task<IActionResult> GetVatReport(
        [FromQuery] ReportDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService
                    .GetVatReportAsync(
                        request,
                        cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }


    [HttpGet("receivables")]
    public async Task<IActionResult> GetReceivablesReport(
        [FromQuery] OutstandingReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService
                    .GetReceivablesReportAsync(
                        request,
                        cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    [HttpGet("payables")]
    public async Task<IActionResult> GetPayablesReport(
        [FromQuery] OutstandingReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportService
                    .GetPayablesReportAsync(
                        request,
                        cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    // =====================================================
    // EXPORT REPORT
    // =====================================================

    [HttpGet("export/{reportType}")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ExportReport(
        [FromRoute] string reportType,
        [FromQuery] ReportExportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _reportExportService.ExportAsync(
                    reportType,
                    request,
                    cancellationToken);

            return File(
                result.Content,
                result.ContentType,
                result.FileName);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }
}