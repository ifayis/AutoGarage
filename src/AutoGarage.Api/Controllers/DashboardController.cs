using AutoGarage.Application.Features.Finance;
using AutoGarage.Application.Features.Vehicles;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/dashboard")]
[Authorize]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(
        IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(
        [FromQuery] FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _dashboardService.GetSummaryAsync(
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


    [HttpGet("trends")]
    public async Task<IActionResult> GetTrends(
        [FromQuery] FinanceDateRangeRequest request,
        [FromQuery] string? groupBy = "Daily",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _dashboardService.GetTrendsAsync(
                    request,
                    groupBy,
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


    [HttpGet("inventory-summary")]
    public async Task<IActionResult> GetInventorySummary(
        CancellationToken cancellationToken = default)
    {
        var result =
            await _dashboardService.GetInventorySummaryAsync(
                cancellationToken);

        return Ok(result);
    }

    [HttpGet("stock-alerts")]
    public async Task<IActionResult> GetStockAlerts(
        [FromQuery] string? stockStatus,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _dashboardService.GetStockAlertsAsync(
                    stockStatus,
                    limit,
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


    [HttpGet("top-products")]
    public async Task<IActionResult> GetTopProducts(
        [FromQuery] FinanceDateRangeRequest request,
        [FromQuery] string? sortBy = "Quantity",
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _dashboardService.GetTopProductsAsync(
                    request,
                    sortBy,
                    limit,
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

    [HttpGet("recent-sales")]
    public async Task<IActionResult> GetRecentSales(
        [FromQuery] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        var result =
            await _dashboardService.GetRecentSalesAsync(
                limit,
                cancellationToken);

        return Ok(result);
    }


    [HttpGet("recent-purchases")]
    public async Task<IActionResult> GetRecentPurchases(
        [FromQuery] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        var result =
            await _dashboardService.GetRecentPurchasesAsync(
                limit,
                cancellationToken);

        return Ok(result);
    }

    [HttpGet("vehicle-count")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(
        typeof(VehicleCountResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(
        StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetVehicleCount(
        [FromServices] IVehicleService vehicleService,
        CancellationToken cancellationToken = default)
    {
        var result = await vehicleService.GetVehicleCountAsync(
            cancellationToken);

        return Ok(result);
    }
}