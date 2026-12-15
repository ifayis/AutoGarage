using AutoGarage.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoGarage.Api.Controllers;

[ApiController]
[Route("api/v1/sales")]
[Authorize]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class SaleInvoiceController : ControllerBase
{
    private readonly ISaleInvoiceService _invoiceService;
    private readonly ISaleInvoicePdfService _invoicePdfService;
    private readonly ISaleReceiptPdfService _receiptPdfService;

    public SaleInvoiceController(
        ISaleInvoiceService invoiceService,
        ISaleInvoicePdfService invoicePdfService,
        ISaleReceiptPdfService receiptPdfService)
    {
        _invoiceService = invoiceService;
        _invoicePdfService = invoicePdfService;
        _receiptPdfService = receiptPdfService;
    }


    [HttpGet("{saleId:guid}/invoice")]
    public async Task<IActionResult> GetInvoice(
        Guid saleId,
        [FromQuery] int? revisionNumber = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _invoiceService.GetAsync(
                saleId,
                revisionNumber,
                cancellationToken);

            if (result == null)
            {
                return NotFound(new
                {
                    error = "Sale or invoice revision not found."
                });
            }

            return Ok(result);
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


    [HttpGet("{saleId:guid}/invoice/revisions")]
    public async Task<IActionResult> GetRevisions(
        Guid saleId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _invoiceService.GetRevisionsAsync(
                    saleId,
                    cancellationToken);

            if (result == null)
            {
                return NotFound(new
                {
                    error = "Sale not found."
                });
            }

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                error = ex.Message
            });
        }
    }


    [HttpGet("{saleId:guid}/invoice/pdf")]
    public async Task<IActionResult> GetInvoicePdf(
        Guid saleId,
        [FromQuery] string? paperSize = null,
        [FromQuery] int? revisionNumber = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _invoicePdfService.GenerateAsync(
                    saleId,
                    paperSize,
                    revisionNumber,
                    cancellationToken);

            if (result == null)
            {
                return NotFound(new
                {
                    error = "Sale or invoice revision not found."
                });
            }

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


    [HttpGet("{saleId:guid}/receipt/pdf")]
    public async Task<IActionResult> GetReceiptPdf(
        Guid saleId,
        [FromQuery] string? paperSize = null,
        [FromQuery] int? revisionNumber = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _receiptPdfService.GenerateAsync(
                    saleId,
                    paperSize,
                    revisionNumber,
                    cancellationToken);

            if (result == null)
            {
                return NotFound(new
                {
                    error = "Sale or invoice revision not found."
                });
            }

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


    [HttpPost("{saleId:guid}/invoice/reconstruct")]
    public async Task<IActionResult> ReconstructLegacyInvoice(
        Guid saleId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result =
                await _invoiceService.ReconstructLegacyAsync(
                    saleId,
                    cancellationToken);

            if (result == null)
            {
                return NotFound(new
                {
                    error = "Sale not found."
                });
            }

            return Ok(result);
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