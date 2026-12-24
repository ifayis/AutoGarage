using AutoGarage.Api.Infrastructure;
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using System.Security.Claims;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/backups")]
[Authorize(Roles = "Admin")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class BackupsController : ControllerBase
{
    private readonly IBackupHistoryQueryService _history;
    private readonly IBackupProtectionService _protection;
    private readonly ILogger<BackupsController> _logger;
    private readonly IBackupVerificationService _verification;

    public BackupsController(
        IBackupHistoryQueryService history,
        IBackupProtectionService protection,
        IBackupVerificationService verification,
        ILogger<BackupsController> logger)
    {
        _history = history ??
            throw new ArgumentNullException(nameof(history));

        _protection = protection ??
            throw new ArgumentNullException(nameof(protection));

        _verification = verification ??
            throw new ArgumentNullException(nameof(verification));

        _logger = logger ??
            throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet]
    public async Task<ActionResult<BackupHistoryPagedResponse>>
        GetHistory(
            [FromQuery] BackupHistoryRequest request,
            CancellationToken cancellationToken)
    {
        var result = await _history.GetHistoryAsync(
            request,
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BackupHistoryResponse>>
        GetDetails(
            [FromRoute] Guid id,
            CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return BadRequest(new
            {
                Message = "A valid backup ID is required."
            });
        }

        var result = await _history.GetDetailsAsync(
            id,
            cancellationToken);

        if (result is null)
        {
            return NotFound(new
            {
                Message = "Backup history record not found."
            });
        }

        return Ok(result);
    }

    [HttpPatch("{id:guid}/protection")]
    [Authorize(Policy = RestoreAuthorizationPolicy.PolicyName)]
    [ProducesResponseType(
        typeof(BackupHistoryResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        StatusCodes.Status404NotFound)]
    [ProducesResponseType(
        StatusCodes.Status409Conflict)]
    [ProducesResponseType(
        StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<BackupHistoryResponse>>
    SetProtection(
        [FromRoute] Guid id,
        [FromBody] BackupProtectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!Request.IsHttps)
        {
            return BadRequest(new
            {
                Message = "Backup protection requires HTTPS."
            });
        }

        if (id == Guid.Empty)
        {
            return BadRequest(new
            {
                Message = "A valid backup ID is required."
            });
        }

        if (request?.IsProtected is not bool isProtected)
        {
            return BadRequest(new
            {
                Message = "A protection value is required."
            });
        }

        var userIdClaim =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        if (!long.TryParse(
                userIdClaim,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var administratorId) ||
            administratorId <= 0)
        {
            return Forbid();
        }

        try
        {
            var result = await _protection.SetProtectionAsync(
                id,
                isProtected,
                administratorId,
                cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    Message = "Backup history record not found."
                });
            }

            _logger.LogInformation(
                "Backup protection request completed for " +
                "backup {BackupId}, administrator {UserId}, " +
                "protected state {IsProtected}.",
                id,
                administratorId,
                result.IsProtected);

            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (BackupProtectionConflictException ex)
        {
            _logger.LogWarning(
                "Backup protection conflict for backup " +
                "{BackupId}, administrator {UserId}.",
                id,
                administratorId);

            return Conflict(new
            {
                Message = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Backup protection failed for backup " +
                "{BackupId}, administrator {UserId}. " +
                "Error type: {ErrorType}.",
                id,
                administratorId,
                ex.GetType().Name);

            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    Message =
                        "Backup protection could not be confirmed. " +
                        "Refresh the backup history before retrying."
                });
        }
    }

    [HttpPost("{id:guid}/verify")]
    [Authorize(Policy = RestoreAuthorizationPolicy.PolicyName)]
    [ProducesResponseType(
    typeof(BackupVerificationResponse),
    StatusCodes.Status200OK)]
    [ProducesResponseType(
    StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
    StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(
    StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
    typeof(BackupVerificationResponse),
    StatusCodes.Status404NotFound)]
    [ProducesResponseType(
    typeof(BackupVerificationResponse),
    StatusCodes.Status409Conflict)]
    [ProducesResponseType(
    StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<BackupVerificationResponse>>
    VerifyBackup(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        if (!Request.IsHttps)
        {
            return BadRequest(new
            {
                Message = "Backup verification requires HTTPS."
            });
        }

        if (id == Guid.Empty)
        {
            return BadRequest(new
            {
                Message = "A valid backup ID is required."
            });
        }

        var userIdClaim =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        if (!long.TryParse(
                userIdClaim,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var administratorId) ||
            administratorId <= 0)
        {
            return Forbid();
        }

        try
        {
            var result = await _verification.VerifyAsync(
                id,
                cancellationToken);

            if (result.FailureCode == "BackupNotFound")
            {
                return NotFound(result);
            }

            if (!result.IsVerified)
            {
                _logger.LogWarning(
                    "Backup verification rejected for backup " +
                    "{BackupId}, administrator {UserId}, " +
                    "failure code {FailureCode}.",
                    id,
                    administratorId,
                    result.FailureCode);

                return Conflict(result);
            }

            _logger.LogInformation(
                "Backup verification succeeded for backup " +
                "{BackupId}, administrator {UserId}.",
                id,
                administratorId);

            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Backup verification unavailable for backup " +
                "{BackupId}, administrator {UserId}. " +
                "Error type: {ErrorType}.",
                id,
                administratorId,
                ex.GetType().Name);

            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    Message =
                        "Backup verification is currently unavailable."
                });
        }
    }
}