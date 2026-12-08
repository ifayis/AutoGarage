using AutoGarage.Application.Features.Payables;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/payables")]
[Authorize]
public sealed class PayablesController : ControllerBase
{
    private readonly IPayableService _service;

    public PayablesController(
        IPayableService service)
    {
        _service = service;
    }

    [HttpGet("summary")]
    [ProducesResponseType(
        typeof(PayableSummaryResponse),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary(
        CancellationToken cancellationToken)
    {
        var result = await _service.GetSummaryAsync(
            cancellationToken);

        return Ok(result);
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(PayablePagedResponse<
            SupplierPayableResponse>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] bool outstandingOnly = true,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _service.GetAllAsync(
                search,
                outstandingOnly,
                page,
                pageSize,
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

    [HttpGet("{supplierId:guid}")]
    [ProducesResponseType(
        typeof(SupplierPayableResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetBySupplierId(
        Guid supplierId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service
                .GetBySupplierIdAsync(
                    supplierId,
                    cancellationToken);

            return result is null
                ? NotFound()
                : Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    [HttpGet("{supplierId:guid}/purchases")]
    [ProducesResponseType(
        typeof(PayablePagedResponse<
            PayablePurchaseResponse>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetPurchases(
        Guid supplierId,
        [FromQuery] string? paymentStatus,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _service.GetPurchasesAsync(
                supplierId,
                paymentStatus,
                page,
                pageSize,
                cancellationToken);

            return result is null
                ? NotFound()
                : Ok(result);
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