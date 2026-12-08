using AutoGarage.Application.Features.Finance;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/finance")]
[Authorize]
public sealed class FinanceController : ControllerBase
{
    private readonly IFinanceService _financeService;

    public FinanceController(
        IFinanceService financeService)
    {
        _financeService = financeService;
    }


    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(
        [FromQuery] FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _financeService
                .GetSummaryAsync(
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
    public async Task<IActionResult> GetProfitLoss(
        [FromQuery] FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _financeService
                .GetProfitLossAsync(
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


    [HttpGet("profit-trend")]
    public async Task<IActionResult> GetProfitTrend(
        [FromQuery] FinanceDateRangeRequest request,
        [FromQuery] string? groupBy = "Daily",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _financeService
                .GetProfitTrendAsync(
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


    [HttpGet("cash-flow")]
    public async Task<IActionResult> GetCashFlow(
        [FromQuery] FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _financeService
                .GetCashFlowAsync(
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


    [HttpGet("vat-summary")]
    public async Task<IActionResult> GetVatSummary(
        [FromQuery] FinanceDateRangeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _financeService
                .GetVatSummaryAsync(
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


    [HttpGet("financial-position")]
    public async Task<IActionResult> GetFinancialPosition(
        CancellationToken cancellationToken = default)
    {
        var result = await _financeService
            .GetFinancialPositionAsync(
                cancellationToken);

        return Ok(result);
    }
}