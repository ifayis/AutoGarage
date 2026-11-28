
using AutoGarage.Application.Features.StockBalances;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/stock-balances")]
[Authorize]
public sealed class StockBalancesController : ControllerBase
{
    private readonly IStockBalanceService _service;

    public StockBalancesController(
        IStockBalanceService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(StockBalancePagedResponse),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? stockStatus,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _service.GetAllAsync(
                search,
                categoryId,
                stockStatus,
                false,
                page,
                pageSize,
                cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{productId:guid}")]
    [ProducesResponseType(
        typeof(StockBalanceResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByProductId(
        Guid productId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetByProductIdAsync(
                productId,
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Product not found."
                });
            }

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("low-stock")]
    [ProducesResponseType(
        typeof(StockBalancePagedResponse),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLowStock(
        [FromQuery] string? search,
        [FromQuery] Guid? categoryId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _service.GetAllAsync(
                search,
                categoryId,
                null,
                true,
                page,
                pageSize,
                cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
