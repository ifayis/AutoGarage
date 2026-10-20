
using AutoGarage.Application.Features.Sales;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/sales")]
[Authorize]
public sealed class SalesController : ControllerBase
{
    private readonly ISaleService _saleService;

    public SalesController(ISaleService saleService)
    {
        _saleService = saleService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _saleService.GetAllAsync(
                search, fromDate, toDate, status,
                page, pageSize, cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _saleService.GetByIdAsync(id, cancellationToken);

        return result is null
            ? NotFound(new { message = "Sale not found." })
            : Ok(result);
    }

    [HttpPost("draft")]
    public async Task<IActionResult> CreateDraft(
        [FromBody] SaleCreateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _saleService.CreateDraftAsync(
                request, cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new { id = result.SaleId },
                result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _saleService.CompleteAsync(
                id, cancellationToken);

            return result is null
                ? NotFound(new { message = "Sale not found." })
                : Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/payments")]
    public async Task<IActionResult> AddPayment(
        Guid id,
        [FromBody] SalePaymentCreateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _saleService.AddPaymentAsync(
                id, request, cancellationToken);

            return result is null
                ? NotFound(new { message = "Sale not found." })
                : Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}
