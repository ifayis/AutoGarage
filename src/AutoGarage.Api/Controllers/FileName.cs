
using AutoGarage.Application.Features.Products;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/products")]
[Authorize]
public class ProductsController : ControllerBase
{
    private readonly IProductService _service;

    public ProductsController(IProductService service)
    {
        _service = service;
    }

    private long? CurrentUserId
    {
        get
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return long.TryParse(value, out var id) ? id : null;
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] long? categoryId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _service.GetAllAsync(
                search, categoryId, page, pageSize,
                cancellationToken: cancellationToken));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("deleted")]
    public async Task<IActionResult> GetDeleted(
        [FromQuery] string? search,
        [FromQuery] long? categoryId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _service.GetAllAsync(
                search, categoryId, page, pageSize,
                includeDeleted: true,
                cancellationToken: cancellationToken));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(
        long id, CancellationToken cancellationToken)
    {
        var product = await _service.GetByIdAsync(id, cancellationToken);

        return product is null
            ? NotFound(new { message = "Product not found." })
            : Ok(product);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var id = await _service.CreateAsync(
                request, CurrentUserId, cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new { id },
                new { productId = id, message = "Product created successfully." });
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

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _service.UpdateAsync(
                id, request, CurrentUserId, cancellationToken);

            return updated
                ? Ok(new { message = "Product updated successfully." })
                : NotFound(new { message = "Active product not found." });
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

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(
        long id, CancellationToken cancellationToken)
    {
        var deleted = await _service.SoftDeleteAsync(
            id, CurrentUserId, cancellationToken);

        return deleted
            ? Ok(new { message = "Product moved to deleted products." })
            : NotFound(new { message = "Active product not found." });
    }

    [HttpPost("{id:long}/restore")]
    public async Task<IActionResult> Restore(
        long id, CancellationToken cancellationToken)
    {
        var restored = await _service.RestoreAsync(id, cancellationToken);

        return restored
            ? Ok(new { message = "Product restored successfully." })
            : NotFound(new { message = "Deleted product not found." });
    }
}
