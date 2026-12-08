using AutoGarage.Application.Features.Receivables;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/receivables")]
[Authorize]
public sealed class ReceivablesController : ControllerBase
{
    private readonly IReceivableService _service;

    public ReceivablesController(
        IReceivableService service)
    {
        _service = service;
    }

    [HttpGet("summary")]
    [ProducesResponseType(
        typeof(ReceivableSummaryResponse),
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
        typeof(ReceivablePagedResponse<
            CustomerReceivableResponse>),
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

    [HttpGet("{customerId:guid}")]
    [ProducesResponseType(
        typeof(CustomerReceivableResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetByCustomerId(
        Guid customerId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service
                .GetByCustomerIdAsync(
                    customerId,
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

    [HttpGet("{customerId:guid}/invoices")]
    [ProducesResponseType(
        typeof(ReceivablePagedResponse<
            ReceivableInvoiceResponse>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetInvoices(
        Guid customerId,
        [FromQuery] string? paymentStatus,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _service.GetInvoicesAsync(
                customerId,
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

    [HttpGet("unassigned")]
    [ProducesResponseType(
        typeof(ReceivablePagedResponse<
            ReceivableInvoiceResponse>),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnassignedInvoices(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _service
            .GetUnassignedInvoicesAsync(
                page,
                pageSize,
                cancellationToken);

        return Ok(result);
    }
}