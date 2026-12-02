
using AutoGarage.Application.Features.ProductLocations;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/products/{productId:guid}/locations")]
[Authorize]
public sealed class ProductLocationsController : ControllerBase
{
    private readonly IProductLocationService _service;

    public ProductLocationsController(
        IProductLocationService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyList<ProductLocationResponse>),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        Guid productId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetByProductIdAsync(
                productId,
                cancellationToken);

            return result is null
                ? NotFound()
                : Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost]
    [ProducesResponseType(
        typeof(ProductLocationResponse),
        StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        Guid productId,
        [FromBody] ProductLocationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.CreateAsync(
                productId,
                request,
                cancellationToken);

            if (result is null)
                return NotFound();

            return StatusCode(
                StatusCodes.Status201Created,
                result);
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

    [HttpPut("{id:guid}")]
    [ProducesResponseType(
        typeof(ProductLocationResponse),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        Guid productId,
        Guid id,
        [FromBody] ProductLocationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.UpdateAsync(
                productId,
                id,
                request,
                cancellationToken);

            return result is null
                ? NotFound()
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

    [HttpPatch("{id:guid}/primary")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetPrimary(
        Guid productId,
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _service.SetPrimaryAsync(
                productId,
                id,
                cancellationToken);

            return updated
                ? NoContent()
                : NotFound();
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

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(
        Guid productId,
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var deleted = await _service.DeleteAsync(
                productId,
                id,
                cancellationToken);

            return deleted
                ? NoContent()
                : NotFound();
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
