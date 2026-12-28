using System.Data;
using AutoGarage.Application.Features.Invoices;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class SaleInvoiceRepository
    : ISaleInvoiceRepository
{
    private readonly AutoGarageDbContext _context;

    private readonly ISaleInvoiceSnapshotService
        _snapshotService;

    public SaleInvoiceRepository(
        AutoGarageDbContext context,
        ISaleInvoiceSnapshotService snapshotService)
    {
        _context = context;
        _snapshotService = snapshotService;
    }

    public async Task<SaleInvoiceReadResult?> GetAsync(
        Guid saleId,
        int? revisionNumber = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var sale = await _context.Sales
            .AsNoTracking()
            .Where(x => x.SaleId == saleId)
            .Select(x => new
            {
                x.SaleId,
                x.CustomerId,
                x.GrandTotal,
                x.Status,
                x.IsDeleted
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (sale == null)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return null;
        }

        var snapshots = _context.SaleInvoiceSnapshots
            .AsNoTracking()
            .Where(x => x.SaleId == saleId);

        var latestRevision = await snapshots
            .MaxAsync(
                x => (int?)x.RevisionNumber,
                cancellationToken);

        if (!latestRevision.HasValue)
        {
            throw new InvalidOperationException(
                "This sale has no historical invoice snapshot. " +
                "Legacy invoice reconstruction is required.");
        }

        var selectedRevision =
            revisionNumber ?? latestRevision.Value;

        var snapshot = await snapshots
            .Include(x => x.Items)
            .AsSplitQuery()
            .SingleOrDefaultAsync(
                x => x.RevisionNumber == selectedRevision,
                cancellationToken);

        if (snapshot == null)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return null;
        }

        var isLatestRevision =
            selectedRevision == latestRevision.Value;

        var isCancelled =
            sale.IsDeleted ||
            string.Equals(
                sale.Status,
                "Cancelled",
                StringComparison.OrdinalIgnoreCase);

        var payments =
            new List<SaleInvoicePaymentResponse>();

        if (isLatestRevision &&
            !isCancelled &&
            sale.Status == "Completed")
        {
            payments = await _context.SalePayments
                .AsNoTracking()
                .Where(x => x.SaleId == saleId)
                .OrderBy(x => x.PaidAt)
                .ThenBy(x => x.SalePaymentId)
                .Select(x =>
                    new SaleInvoicePaymentResponse
                    {
                        SalePaymentId = x.SalePaymentId,

                        PaymentMethod = x.PaymentMethod,

                        Amount = x.Amount,

                        PaymentReference =
                            x.PaymentReference,

                        PaidAt = x.PaidAt
                    })
                .ToListAsync(cancellationToken);
        }

        var invoiceSettings = await _context
            .InvoiceSettings
            .AsNoTracking()
            .OrderBy(x => x.InvoiceSettingsId)
            .Select(x => new
            {
                x.PrintCopies,
                x.AutoOpenPrintDialog
            })
            .Take(2)
            .ToListAsync(cancellationToken);

        if (invoiceSettings.Count > 1)
        {
            throw new InvalidOperationException(
                "Multiple invoice settings records exist.");
        }

        var settings = invoiceSettings.SingleOrDefault();

        var printCopies = settings?.PrintCopies ?? 1;

        if (printCopies < 1 || printCopies > 5)
        {
            throw new InvalidOperationException(
                "Invalid configured print copies.");
        }

        var result = new SaleInvoiceReadResult
        {
            Snapshot = snapshot,

            IsLatestRevision = isLatestRevision,

            IsCancelled = isCancelled,

            Status = sale.Status,

            CurrentGrandTotal = sale.GrandTotal,

            CurrentCustomerId = sale.CustomerId,

            PrintCopies = printCopies,

            AutoOpenPrintDialog =
                settings?.AutoOpenPrintDialog ?? false,

            Payments = payments
        };

        await transaction.CommitAsync(
            cancellationToken);

        return result;
    }

    public async Task<
        IReadOnlyList<SaleInvoiceRevisionResponse>?>
        GetRevisionsAsync(
            Guid saleId,
            CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var saleExists = await _context.Sales
            .AsNoTracking()
            .AnyAsync(
                x => x.SaleId == saleId,
                cancellationToken);

        if (!saleExists)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return null;
        }

        var revisions = await _context
            .SaleInvoiceSnapshots
            .AsNoTracking()
            .Where(x => x.SaleId == saleId)
            .OrderByDescending(x => x.RevisionNumber)
            .Select(x => new SaleInvoiceRevisionResponse
            {
                SaleInvoiceSnapshotId =
                    x.SaleInvoiceSnapshotId,

                RevisionNumber = x.RevisionNumber,

                InvoiceNumber = x.InvoiceNumber,

                CapturedAtUtc = x.CapturedAtUtc,

                IsLegacyReconstruction =
                    x.IsLegacyReconstruction,

                SubTotal = x.SubTotal,

                DiscountAmount = x.DiscountAmount,

                LabourCharge = x.LabourCharge,

                VATAmount = x.VATAmount,

                GrandTotal = x.GrandTotal,

                AmountPaid = x.AmountPaid,

                BalanceDue = x.BalanceDue
            })
            .ToListAsync(cancellationToken);

        if (revisions.Count > 0)
        {
            revisions[0].IsLatestRevision = true;
        }

        await transaction.CommitAsync(
            cancellationToken);

        return revisions;
    }

    public async Task<bool> ReconstructLegacyAsync(
        Guid saleId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var sale = await _context.Sales
            .Include(x => x.SaleItems)
            .SingleOrDefaultAsync(
                x => x.SaleId == saleId,
                cancellationToken);

        if (sale == null)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return false;
        }

        var hasSnapshot = await _context
            .SaleInvoiceSnapshots
            .AnyAsync(
                x => x.SaleId == saleId,
                cancellationToken);

        if (hasSnapshot)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return true;
        }

        if (sale.IsDeleted ||
            sale.Status != "Completed")
        {
            throw new InvalidOperationException(
                "Only active completed legacy sales " +
                "can be reconstructed.");
        }

        await _snapshotService.CaptureAsync(
            sale,
            isNewSale: false,
            cancellationToken: cancellationToken);

        await _context.SaveChangesAsync(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return true;
    }
}