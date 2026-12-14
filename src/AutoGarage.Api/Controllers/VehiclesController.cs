using System.Security.Claims;
using AutoGarage.Application.Features.Vehicles;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/vehicles")]
[Authorize(Roles = "Admin")]
public sealed class VehiclesController : ControllerBase
{
    private readonly IVehicleService _vehicleService;

    public VehiclesController(
        IVehicleService vehicleService)
    {
        _vehicleService = vehicleService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] VehicleQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.GetAllAsync(
                request,
                cancellationToken);

            return Ok(result);
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        [FromQuery] bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.GetByIdAsync(
                id,
                includeDeleted,
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Vehicle not found."
                });
            }

            return Ok(result);
        });
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup(
        [FromQuery] string registrationNumber,
        [FromQuery] bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService
                .GetByRegistrationNumberAsync(
                    registrationNumber,
                    includeDeleted,
                    cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message =
                        "No vehicle found with this registration number."
                });
            }

            return Ok(result);
        });
    }

    [HttpGet("suggestions")]
    public async Task<IActionResult> GetSuggestions(
        [FromQuery] string? manufacturer = null,
        [FromQuery] string? vehicleName = null,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService
                .GetSuggestionsAsync(
                    manufacturer,
                    vehicleName,
                    cancellationToken);

            return Ok(result);
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateVehicleRequest request,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.CreateAsync(
                request,
                GetCurrentUserId(),
                cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new
                {
                    id = result.VehicleId
                },
                result);
        });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateVehicleRequest request,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.UpdateAsync(
                id,
                request,
                GetCurrentUserId(),
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Vehicle not found."
                });
            }

            return Ok(result);
        });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var deleted = await _vehicleService.DeleteAsync(
                id,
                GetCurrentUserId(),
                cancellationToken);

            if (!deleted)
            {
                return NotFound(new
                {
                    message = "Vehicle not found."
                });
            }

            return Ok(new
            {
                message = "Vehicle deleted successfully."
            });
        });
    }

    [HttpPatch("{id:guid}/restore")]
    public async Task<IActionResult> Restore(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.RestoreAsync(
                id,
                GetCurrentUserId(),
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Vehicle not found."
                });
            }

            return Ok(result);
        });
    }

    [HttpGet("{id:guid}/visits")]
    public async Task<IActionResult> GetVisits(
        Guid id,
        [FromQuery] VehicleVisitQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.GetVisitsAsync(
                id,
                request,
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Vehicle not found."
                });
            }

            return Ok(result);
        });
    }

    [HttpGet("{id:guid}/visits/{visitId:guid}")]
    public async Task<IActionResult> GetVisitById(
        Guid id,
        Guid visitId,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.GetVisitByIdAsync(
                id,
                visitId,
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Vehicle visit not found."
                });
            }

            return Ok(result);
        });
    }

    [HttpPost("{id:guid}/visits")]
    public async Task<IActionResult> AddVisit(
        Guid id,
        [FromBody] CreateVehicleVisitRequest request,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.AddVisitAsync(
                id,
                request,
                GetCurrentUserId(),
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Vehicle not found."
                });
            }

            return CreatedAtAction(
                nameof(GetVisitById),
                new
                {
                    id,
                    visitId = result.VehicleVisitId
                },
                result);
        });
    }

    [HttpPut("{id:guid}/visits/{visitId:guid}")]
    public async Task<IActionResult> UpdateVisit(
        Guid id,
        Guid visitId,
        [FromBody] UpdateVehicleVisitRequest request,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _vehicleService.UpdateVisitAsync(
                id,
                visitId,
                request,
                GetCurrentUserId(),
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Vehicle or vehicle visit not found."
                });
            }

            return Ok(result);
        });
    }

    private long? GetCurrentUserId()
    {
        var claimTypes = new[]
        {
            ClaimTypes.NameIdentifier,
            "sub",
            "userId",
            "UserId",
            "nameid"
        };

        foreach (var claimType in claimTypes)
        {
            var value = User.FindFirst(claimType)?.Value;

            if (long.TryParse(value, out var userId) &&
                userId > 0)
            {
                return userId;
            }
        }

        return null;
    }

    private async Task<IActionResult> ExecuteAsync(
        Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new
            {
                message = ex.Message
            });
        }
    }
}