
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/backup-retention")]
[Authorize(Roles = "Admin")]
public sealed class BackupRetentionController : ControllerBase
{
    private readonly IBackupRetentionPreviewService _previewService;

    public BackupRetentionController(
        IBackupRetentionPreviewService previewService)
    {
        _previewService = previewService
            ?? throw new ArgumentNullException(nameof(previewService));
    }

    [HttpGet("preview")]
    public async Task<ActionResult<IReadOnlyList<BackupRetentionPreviewItem>>>
        GetPreview(CancellationToken cancellationToken)
    {
        var result = await _previewService.GetPreviewAsync(
            cancellationToken);

        return Ok(result);
    }
}
