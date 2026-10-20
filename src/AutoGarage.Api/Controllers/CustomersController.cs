
using AutoGarage.Application.Features.Customers;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/customers")]
[Authorize]
public sealed class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;

    public CustomersController(ICustomerService customerService)
    {
        _customerService = customerService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] bool includeDeleted = false,
        [FromQuery] bool? isActive = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _customerService.GetAllAsync(
            search, includeDeleted, isActive,
            page, pageSize, cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var customer = await _customerService.GetByIdAsync(
            id, cancellationToken);

        return customer is null
            ? NotFound(new { message = "Customer not found." })
            : Ok(customer);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CustomerCreateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var customer = await _customerService.CreateAsync(
                request, cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new { id = customer.CustomerId },
                customer);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] CustomerUpdateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var customer = await _customerService.UpdateAsync(
                id, request, cancellationToken);

            return customer is null
                ? NotFound(new { message = "Customer not found." })
                : Ok(customer);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var deleted = await _customerService.DeleteAsync(
            id, cancellationToken);

        return deleted
            ? Ok(new { message = "Customer deleted successfully." })
            : NotFound(new { message = "Customer not found." });
    }

    [HttpPatch("{id:guid}/restore")]
    public async Task<IActionResult> Restore(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var restored = await _customerService.RestoreAsync(
                id, cancellationToken);

            return restored
                ? Ok(new { message = "Customer restored successfully." })
                : NotFound(new
                {
                    message = "Deleted customer not found."
                });
        }
        catch (ArgumentException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}
