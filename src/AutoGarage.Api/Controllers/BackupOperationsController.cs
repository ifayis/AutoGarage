
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/backup-operations")]
[Authorize(Roles = "Admin")]
public sealed class BackupOperationsController : ControllerBase
{
    private readonly IBackupCreationWorkflow _workflow;
    private readonly IConfiguration _configuration;

    public BackupOperationsController(
        IBackupCreationWorkflow workflow,
        IConfiguration configuration)
    {
        _workflow = workflow;
        _configuration = configuration;
    }

    [HttpPost("create")]
    public async Task<ActionResult<BackupOperationResponse>> Create(
        [FromBody] CreateBackupRequest request,
        CancellationToken cancellationToken)
    {
        if (!_configuration.GetValue<bool>(
            "Backups:EnableApiCreation"))
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    Message = "Backup creation is not enabled."
                });
        }

        var result = await _workflow.CreateAsync(
            request,
            cancellationToken);

        return Ok(result);
    }
}
