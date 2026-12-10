using AutoGarage.Application.Features.Settings.Company;
using AutoGarage.Application.Features.Settings.Invoice;
using AutoGarage.Application.Features.Settings.NumberSequences;
using AutoGarage.Application.Features.Settings.System;
using AutoGarage.Application.Features.Settings.VAT;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/settings")]
[Authorize]
public sealed class SettingsController : ControllerBase
{
    private const long MaxLogoSize =
        2 * 1024 * 1024;

    private const long MaxLogoRequestSize =
        MaxLogoSize + (64 * 1024);

    private readonly ICompanySettingsService
        _companySettingsService;
    private readonly ICompanyLogoService
        _companyLogoService;
    private readonly IInvoiceSettingsService
        _invoiceSettingsService;
    private readonly INumberSequenceService 
        _numberSequenceService;
    private readonly IVatSettingsService
        _vatSettingsService;
    private readonly ISystemSettingsService
    _systemSettingsService;
    private readonly ISettingsSummaryService
        _settingsSummaryService;

    public SettingsController(
        ICompanySettingsService companySettingsService,
        ICompanyLogoService companyLogoService,
        IInvoiceSettingsService invoiceSettingsService,
        INumberSequenceService numberSequenceService,
        IVatSettingsService vatSettingsService,
        ISystemSettingsService systemSettingsService,
        ISettingsSummaryService settingsSummaryService)
    {
        _companySettingsService =
            companySettingsService;

        _companyLogoService =
            companyLogoService;

        _invoiceSettingsService =
            invoiceSettingsService;

        _numberSequenceService = 
            numberSequenceService;

        _vatSettingsService = 
            vatSettingsService;

        _systemSettingsService =
            systemSettingsService;

        _settingsSummaryService =
            settingsSummaryService;
    }


    [HttpGet("company")]
    public async Task<IActionResult> GetCompanySettings(
        CancellationToken cancellationToken = default)
    {
        var result =
            await _companySettingsService.GetAsync(
                cancellationToken);

        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("company")]
    public async Task<IActionResult> UpdateCompanySettings(
        [FromBody] UpdateCompanySettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _companySettingsService.UpdateAsync(
                    request,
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

    [Authorize(Roles = "Admin")]
    [HttpPost("company/logo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxLogoRequestSize)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = MaxLogoRequestSize)]
    public async Task<IActionResult> UploadCompanyLogo(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new
            {
                message = "Please select a logo image."
            });
        }

        if (file.Length > MaxLogoSize)
        {
            return BadRequest(new
            {
                message = "Logo file size must not exceed 2 MB."
            });
        }

        try
        {
            await using var stream =
                file.OpenReadStream();

            var result =
                await _companyLogoService.UploadAsync(
                    stream,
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


    [HttpGet("company/logo")]
    [Produces("image/png")]
    public async Task<IActionResult> GetCompanyLogo(
        CancellationToken cancellationToken = default)
    {
        var logo =
            await _companyLogoService.GetAsync(
                cancellationToken);

        if (logo == null)
        {
            return NotFound(new
            {
                message = "Company logo was not found."
            });
        }

        Response.Headers["Cache-Control"] =
            "no-store";

        Response.Headers["X-Content-Type-Options"] =
            "nosniff";

        return File(
            logo,
            "image/png");
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("company/logo")]
    public async Task<IActionResult> DeleteCompanyLogo(
        CancellationToken cancellationToken = default)
    {
        await _companyLogoService.DeleteAsync(
            cancellationToken);

        return NoContent();
    }

    [HttpGet("invoice")]
    public async Task<IActionResult> GetInvoiceSettings(
        CancellationToken cancellationToken = default)
    {
        var result =
            await _invoiceSettingsService.GetAsync(
                cancellationToken);

        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("invoice")]
    public async Task<IActionResult> UpdateInvoiceSettings(
        [FromBody] UpdateInvoiceSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _invoiceSettingsService.UpdateAsync(
                    request,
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

    [HttpGet("number-sequences")]
    public async Task<IActionResult> GetNumberSequences(
    CancellationToken cancellationToken = default)
    {
        var result =
            await _numberSequenceService.GetAllAsync(
                cancellationToken);

        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("number-sequences/{id:guid}")]
    public async Task<IActionResult> UpdateNumberSequence(
        Guid id,
        [FromBody] UpdateNumberSequenceRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _numberSequenceService.UpdateAsync(
                    id,
                    request,
                    cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Number sequence not found."
                });
            }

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


    [HttpGet("vat")]
    public async Task<IActionResult> GetVatSettings(
    [FromQuery] DateOnly? effectiveDate,
    CancellationToken cancellationToken = default)
    {
        try
        {
            var result = effectiveDate.HasValue
                ? await _vatSettingsService.GetEffectiveAsync(
                    effectiveDate.Value.ToDateTime(
                        TimeOnly.MinValue),
                    cancellationToken)
                : await _vatSettingsService.GetCurrentAsync(
                    cancellationToken);

            if (result is null)
            {
                return NotFound(new
                {
                    message =
                        "No VAT configuration exists " +
                        "for the requested date."
                });
            }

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

    [HttpGet("vat/history")]
    public async Task<IActionResult> GetVatHistory(
    CancellationToken cancellationToken = default)
    {
        var result = await _vatSettingsService.GetHistoryAsync(
            cancellationToken);

        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("vat")]
    public async Task<IActionResult> CreateVatSettings(
    [FromBody] CreateVatSettingsRequest request,
    CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _vatSettingsService.CreateAsync(
                request,
                cancellationToken);

            return StatusCode(
                StatusCodes.Status201Created,
                result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    [HttpGet("system")]
    public async Task<IActionResult> GetSystemSettings(
        CancellationToken cancellationToken = default)
    {
        var result =
            await _systemSettingsService.GetAsync(
                cancellationToken);

        return Ok(result);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("system")]
    public async Task<IActionResult> UpdateSystemSettings(
        [FromBody] UpdateSystemSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _systemSettingsService.UpdateAsync(
                    request,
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

    [HttpGet("summary")]
    public async Task<IActionResult> GetSettingsSummary(
        CancellationToken cancellationToken = default)
    {
        var result =
            await _settingsSummaryService.GetAsync(
                cancellationToken);

        return Ok(result);
    }
}