using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/dev/invoice-pdf")]
public sealed class InvoicePdfTestController
    : ControllerBase
{
    private readonly ISaleInvoicePdfService _pdfService;

    private readonly IWebHostEnvironment _environment;

    public InvoicePdfTestController(
        ISaleInvoicePdfService pdfService,
        IWebHostEnvironment environment)
    {
        _pdfService = pdfService;
        _environment = environment;
    }

    [HttpGet("{saleId:guid}")]
    public async Task<IActionResult> Generate(
        Guid saleId,
        [FromQuery] string paperSize = "A4",
        [FromQuery] int? revisionNumber = null,
        CancellationToken cancellationToken = default)
    {
        if (!_environment.IsDevelopment())
            return NotFound();

        try
        {
            var result = await _pdfService.GenerateAsync(
                saleId,
                paperSize,
                revisionNumber,
                cancellationToken);

            if (result == null)
                return NotFound();

            Response.Headers["Cache-Control"] = "no-store";

            return File(
                result.Content,
                result.ContentType,
                result.FileName);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                error = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new
            {
                error = ex.Message
            });
        }
    }
}