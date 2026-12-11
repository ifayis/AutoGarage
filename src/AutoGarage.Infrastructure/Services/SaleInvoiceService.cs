using AutoGarage.Application.Common.Utilities;
using AutoGarage.Application.Features.Invoices;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Infrastructure.Services;

public sealed class SaleInvoiceService
    : ISaleInvoiceService
{
    private readonly ISaleInvoiceRepository _repository;

    public SaleInvoiceService(
        ISaleInvoiceRepository repository)
    {
        _repository = repository;
    }

    public async Task<SaleInvoiceResponse?> GetAsync(
        Guid saleId,
        int? revisionNumber = null,
        CancellationToken cancellationToken = default)
    {
        ValidateSaleId(saleId);

        if (revisionNumber.HasValue &&
            revisionNumber.Value < 1)
        {
            throw new ArgumentException(
                "Invoice revision number must be " +
                "greater than zero.");
        }

        var result = await _repository.GetAsync(
            saleId,
            revisionNumber,
            cancellationToken);

        return result == null
            ? null
            : MapResponse(result);
    }

    public async Task<
        IReadOnlyList<SaleInvoiceRevisionResponse>?>
        GetRevisionsAsync(
            Guid saleId,
            CancellationToken cancellationToken = default)
    {
        ValidateSaleId(saleId);

        return await _repository.GetRevisionsAsync(
            saleId,
            cancellationToken);
    }

    public async Task<SaleInvoiceResponse?>
        ReconstructLegacyAsync(
            Guid saleId,
            CancellationToken cancellationToken = default)
    {
        ValidateSaleId(saleId);

        var reconstructed =
            await _repository.ReconstructLegacyAsync(
                saleId,
                cancellationToken);

        if (!reconstructed)
            return null;

        return await GetAsync(
            saleId,
            revisionNumber: null,
            cancellationToken: cancellationToken);
    }

    private static SaleInvoiceResponse MapResponse(
        SaleInvoiceReadResult result)
    {
        var snapshot = result.Snapshot;

        if (snapshot.CurrencyCode != "OMR")
        {
            throw new InvalidOperationException(
                "Unsupported invoice currency.");
        }

        var usesLivePayments =
            result.IsLatestRevision &&
            !result.IsCancelled &&
            result.Status == "Completed";

        if (usesLivePayments)
        {
            if (snapshot.GrandTotal !=
                result.CurrentGrandTotal)
            {
                throw new InvalidOperationException(
                    "The latest invoice snapshot does not " +
                    "match the current sale total.");
            }

            if (snapshot.CustomerId !=
                result.CurrentCustomerId)
            {
                throw new InvalidOperationException(
                    "The latest invoice snapshot does not " +
                    "match the current sale customer.");
            }
        }

        var amountPaid = usesLivePayments
            ? result.Payments.Sum(x => x.Amount)
            : snapshot.AmountPaid;

        if (amountPaid < 0m ||
            amountPaid > snapshot.GrandTotal)
        {
            throw new InvalidOperationException(
                "Invalid invoice payment amount.");
        }

        var balanceDue =
            snapshot.GrandTotal - amountPaid;

        var customerBalance =
            snapshot.PreviousBalance + balanceDue;

        var paymentMethods = usesLivePayments
            ? GetPaymentMethods(result.Payments)
            : snapshot.PaymentMethods;

        var items = snapshot.Items
            .OrderBy(x => x.LineNumber)
            .Select(x => new SaleInvoiceItemResponse
            {
                LineNumber = x.LineNumber,

                ProductCode = x.ProductCode,

                ProductName = x.ProductName,

                Brand = x.Brand,

                Unit = x.Unit,

                Barcode = x.Barcode,

                StoreLocation = x.StoreLocation,

                Quantity = x.Quantity,

                UnitSellingPrice =
                    x.UnitSellingPrice,

                SubTotal = x.SubTotal,

                DiscountAmount = x.DiscountAmount,

                TaxableAmount = x.TaxableAmount,

                VATRate = x.VATRate,

                VATAmount = x.VATAmount,

                LineTotal = x.LineTotal
            })
            .ToList();

        ValidateTotals(
            snapshot.SubTotal,
            snapshot.DiscountAmount,
            snapshot.LabourCharge,
            snapshot.VATAmount,
            snapshot.GrandTotal,
            items);

        return new SaleInvoiceResponse
        {
            SaleId = snapshot.SaleId,

            SaleInvoiceSnapshotId =
                snapshot.SaleInvoiceSnapshotId,

            RevisionNumber =
                snapshot.RevisionNumber,

            IsLatestRevision =
                result.IsLatestRevision,

            IsLegacyReconstruction =
                snapshot.IsLegacyReconstruction,

            IsCancelled = result.IsCancelled,

            Status = result.Status,

            InvoiceNumber = snapshot.InvoiceNumber,

            SaleDate = snapshot.SaleDate,

            CapturedAtUtc = DateTime.SpecifyKind(
                snapshot.CapturedAtUtc,
                DateTimeKind.Utc),

            RetrievedAtUtc = DateTime.UtcNow,

            CurrencyCode = snapshot.CurrencyCode,

            CurrencyDecimalPlaces = 3,

            // Company details

            CompanyName = snapshot.CompanyName,

            ArabicCompanyName =
                snapshot.ArabicCompanyName,

            CompanyPhone1 = snapshot.CompanyPhone1,

            CompanyPhone2 = snapshot.CompanyPhone2,

            CompanyEmail = snapshot.CompanyEmail,

            CompanyCRNumber =
                snapshot.CompanyCRNumber,

            CompanyVATIN = snapshot.CompanyVATIN,

            CompanyPOBox = snapshot.CompanyPOBox,

            CompanyPostalCode =
                snapshot.CompanyPostalCode,

            CompanyAddressLine1 =
                snapshot.CompanyAddressLine1,

            CompanyAddressLine2 =
                snapshot.CompanyAddressLine2,

            CompanyCity = snapshot.CompanyCity,

            CompanyCountry = snapshot.CompanyCountry,

            CompanyLogo = snapshot.CompanyLogo,

            // Bank details

            BankName = snapshot.BankName,

            BankAccountNumber =
                snapshot.BankAccountNumber,

            BankAccountHolderName =
                snapshot.BankAccountHolderName,

            // Customer details

            CustomerId = snapshot.CustomerId,

            CustomerName = snapshot.CustomerName,

            CustomerMobileNumber =
                snapshot.CustomerMobileNumber,

            CustomerEmail = snapshot.CustomerEmail,

            CustomerAddress = snapshot.CustomerAddress,

            CustomerVATIN = snapshot.CustomerVATIN,

            // Financial totals

            TotalQuantity =
                items.Sum(x => (long)x.Quantity),

            SubTotal = snapshot.SubTotal,

            DiscountAmount =
                snapshot.DiscountAmount,

            LabourCharge = snapshot.LabourCharge,

            VATAmount = snapshot.VATAmount,

            GrandTotal = snapshot.GrandTotal,

            AmountInWords = OmrAmountInWords.Convert(
                snapshot.GrandTotal),

            // Original payment information

            OriginalAmountPaid =
                snapshot.AmountPaid,

            OriginalBalanceDue =
                snapshot.BalanceDue,

            OriginalCustomerBalance =
                snapshot.CustomerBalance,

            OriginalPaymentMethods =
                snapshot.PaymentMethods,

            // Display payment information

            AmountPaid = amountPaid,

            BalanceDue = balanceDue,

            PreviousBalance =
                snapshot.PreviousBalance,

            CustomerBalance = customerBalance,

            PaymentStatus = GetPaymentStatus(
                snapshot.GrandTotal,
                amountPaid),

            PaymentMethods = paymentMethods,

            UsesLivePaymentInformation =
                usesLivePayments,

            Notes = snapshot.Notes,

            // Invoice appearance

            InvoiceTitle = snapshot.InvoiceTitle,

            PaperSize = snapshot.PaperSize,

            ShowCompanyLogo =
                snapshot.ShowCompanyLogo,

            ShowVAT = snapshot.ShowVAT,

            ShowCustomerDetails =
                snapshot.ShowCustomerDetails,

            ShowPaymentDetails =
                snapshot.ShowPaymentDetails,

            ShowStoreLocation =
                snapshot.ShowStoreLocation,

            ShowCRNumber = snapshot.ShowCRNumber,

            ShowVATIN = snapshot.ShowVATIN,

            ShowProductCode =
                snapshot.ShowProductCode,

            ShowBarcode = snapshot.ShowBarcode,

            ShowCashierName =
                snapshot.ShowCashierName,

            ShowBankDetails =
                snapshot.ShowBankDetails,

            ShowAmountInWords =
                snapshot.ShowAmountInWords,

            ShowCustomerBalance =
                snapshot.ShowCustomerBalance,

            CashierName = snapshot.CashierName,

            TermsAndConditions =
                snapshot.TermsAndConditions,

            FooterText = snapshot.FooterText,

            // Current printing preferences

            PrintCopies = result.PrintCopies,

            AutoOpenPrintDialog =
                result.AutoOpenPrintDialog,

            Items = items,

            Payments = usesLivePayments
                ? result.Payments.ToList()
                : new List<SaleInvoicePaymentResponse>()
        };
    }

    private static string? GetPaymentMethods(
        IReadOnlyList<SaleInvoicePaymentResponse> payments)
    {
        var methods = payments
            .Select(x => x.PaymentMethod)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToArray();

        return methods.Length == 0
            ? null
            : string.Join(", ", methods);
    }

    private static string GetPaymentStatus(
        decimal grandTotal,
        decimal amountPaid)
    {
        if (amountPaid >= grandTotal)
            return "Paid";

        if (amountPaid == 0m)
            return "Unpaid";

        return "PartiallyPaid";
    }

    private static void ValidateSaleId(Guid saleId)
    {
        if (saleId == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid sale ID is required.");
        }
    }

    private static void ValidateTotals(
        decimal subTotal,
        decimal discountAmount,
        decimal labourCharge,
        decimal vatAmount,
        decimal grandTotal,
        IReadOnlyList<SaleInvoiceItemResponse> items)
    {
        if (items.Count == 0)
        {
            throw new InvalidOperationException(
                "The invoice contains no items.");
        }

        if (subTotal < 0m ||
            discountAmount < 0m ||
            discountAmount > subTotal ||
            labourCharge < 0m ||
            vatAmount < 0m ||
            grandTotal < 0m)
        {
            throw new InvalidOperationException(
                "Invalid invoice financial amounts.");
        }

        foreach (var item in items)
        {
            if (item.Quantity <= 0 ||
                item.UnitSellingPrice < 0m ||
                item.DiscountAmount < 0m ||
                item.VATRate < 0m ||
                item.VATRate > 100m ||
                item.VATAmount < 0m)
            {
                throw new InvalidOperationException(
                    "Invalid invoice item amounts.");
            }

            if (item.SubTotal !=
                item.Quantity * item.UnitSellingPrice)
            {
                throw new InvalidOperationException(
                    "Invoice item subtotal does not reconcile.");
            }

            if (item.TaxableAmount < 0m ||
                item.TaxableAmount !=
                item.SubTotal - item.DiscountAmount)
            {
                throw new InvalidOperationException(
                    "Invoice item taxable amount " +
                    "does not reconcile.");
            }

            if (item.LineTotal !=
                item.TaxableAmount + item.VATAmount)
            {
                throw new InvalidOperationException(
                    "Invoice item total does not reconcile.");
            }
        }

        if (items.Sum(x => x.SubTotal) != subTotal)
        {
            throw new InvalidOperationException(
                "Invoice subtotal does not reconcile.");
        }

        if (items.Sum(x => x.DiscountAmount)
            != discountAmount)
        {
            throw new InvalidOperationException(
                "Invoice discount does not reconcile.");
        }

        if (items.Sum(x => x.VATAmount) != vatAmount)
        {
            throw new InvalidOperationException(
                "Invoice VAT does not reconcile.");
        }

        var expectedTotal =
            subTotal -
            discountAmount +
            labourCharge +
            vatAmount;

        if (expectedTotal != grandTotal)
        {
            throw new InvalidOperationException(
                "Invoice grand total does not reconcile.");
        }
    }
}