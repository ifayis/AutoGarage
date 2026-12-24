using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using AutoGarage.Api.Infrastructure;
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/backups/restore")]
[Authorize(Policy = RestoreAuthorizationPolicy.PolicyName)]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class RestoreAuthorizationController
    : ControllerBase
{
    private readonly IRestoreAdminAuthorizationService
        _administrator;

    private readonly RestoreAuthorizationAttemptGuard
        _attemptGuard;

    private readonly RestoreAuthorizationStore
        _authorizationStore;

    private readonly BackupRestorePreflightService
        _preflight;

    private readonly SqlBackupConnectionFactory
        _connectionFactory;

    private readonly OfflineRestoreJournal
        _journal;

    private readonly ILogger<RestoreAuthorizationController>
        _logger;

    public RestoreAuthorizationController(
        IRestoreAdminAuthorizationService administrator,
        RestoreAuthorizationAttemptGuard attemptGuard,
        RestoreAuthorizationStore authorizationStore,
        BackupRestorePreflightService preflight,
        SqlBackupConnectionFactory connectionFactory,
        OfflineRestoreJournal journal,
        ILogger<RestoreAuthorizationController> logger)
    {
        _administrator = administrator;
        _attemptGuard = attemptGuard;
        _authorizationStore = authorizationStore;
        _preflight = preflight;
        _connectionFactory = connectionFactory;
        _journal = journal;
        _logger = logger;
    }

    [HttpPost("authorize")]
    [ProducesResponseType(
        typeof(RestoreAuthorizationResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<RestoreAuthorizationResponse>>
        AuthorizeRestore(
            [FromBody] RestoreAuthorizationRequest request,
            CancellationToken cancellationToken)
    {
        if (!Request.IsHttps)
        {
            return BadRequest(new
            {
                Message =
                    "Restore authorization requires HTTPS."
            });
        }

        if (request.BackupHistoryId == Guid.Empty)
        {
            return BadRequest(new
            {
                Message = "A valid backup ID is required."
            });
        }

        if (!request.ConfirmRestore)
        {
            return BadRequest(new
            {
                Message =
                    "Explicit restore confirmation is required."
            });
        }

        if (!string.Equals(
                request.ConfirmDatabaseName,
                _connectionFactory.DatabaseName,
                StringComparison.Ordinal))
        {
            return BadRequest(new
            {
                Message =
                    "Database confirmation does not match."
            });
        }

        var userIdClaim =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        var username =
            User.FindFirstValue(ClaimTypes.Name);

        if (!long.TryParse(
                userIdClaim,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var userId) ||
            userId <= 0 ||
            string.IsNullOrWhiteSpace(username))
        {
            return Forbid();
        }

        if (!_attemptGuard.TryBeginVerification(
                out var retryAfterSeconds))
        {
            Response.Headers.RetryAfter =
                retryAfterSeconds.ToString(
                    CultureInfo.InvariantCulture);

            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new
                {
                    Message =
                        "Restore authorization is temporarily " +
                        "unavailable. Try again later.",
                    RetryAfterSeconds = retryAfterSeconds
                });
        }

        bool passwordVerified;

        try
        {
            passwordVerified =
                await _administrator.VerifyAdministratorAsync(
                    userId,
                    username,
                    request.Password,
                    cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _attemptGuard.CancelVerification();
            throw;
        }
        catch (Exception ex)
        {
            _attemptGuard.CancelVerification();

            _logger.LogError(
                "Restore administrator verification failed. " +
                "Error type: {ErrorType}",
                ex.GetType().Name);

            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    Message =
                        "Administrator verification is unavailable."
                });
        }
        finally
        {
            request.Password = string.Empty;
        }

        _attemptGuard.CompleteVerification(passwordVerified);

        if (!passwordVerified)
        {
            _logger.LogWarning(
                "Restore reauthentication rejected " +
                "for administrator {UserId}.",
                userId);

            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    Message =
                        "Administrator verification failed."
                });
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_journal.Inspect() is not null)
            {
                return Conflict(new
                {
                    Message =
                        "An existing restore journal must be " +
                        "reviewed or archived first."
                });
            }

            var verification =
                await _preflight.ValidateForAuthorizationAsync(
                    request.BackupHistoryId,
                    new RestoreBackupRequest
                    {
                        ConfirmRestore = true,
                        RecoveryPassphrase = null
                    },
                    cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            var authorization =
                await _authorizationStore.IssueAsync(
                    userId,
                    request.BackupHistoryId,
                    verification.PackageSha256,
                    cancellationToken);

            _logger.LogInformation(
                "Restore authorization issued for " +
                "administrator {UserId}, backup {BackupId}, " +
                "expires at {ExpiresAtUtc}.",
                userId,
                request.BackupHistoryId,
                authorization.ExpiresAtUtc);

            return Ok(authorization);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (
            ex is InvalidOperationException or
                InvalidDataException or
                CryptographicException or
                FileNotFoundException)
        {
            _logger.LogWarning(
                "Restore authorization rejected for " +
                "backup {BackupId}. Error type: {ErrorType}",
                request.BackupHistoryId,
                ex.GetType().Name);

            return Conflict(new
            {
                Message =
                    "The selected backup could not be " +
                    "authorized for restoration."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Restore authorization failed. " +
                "Error type: {ErrorType}",
                ex.GetType().Name);

            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    Message =
                        "Restore authorization is unavailable."
                });
        }
    }
}