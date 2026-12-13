using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Services;

public sealed class SaleInvoiceSnapshotService
    : ISaleInvoiceSnapshotService
{
    private readonly AutoGarageDbContext _context;
    private readonly ICompanyLogoService _logoService;

    public SaleInvoiceSnapshotService(
        AutoGarageDbContext context,
        ICompanyLogoService logoService)
    {
        _context = context;
        _logoService = logoService;
    }

    public async Task CaptureAsync(
        Sale sale,
        bool isNewSale,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sale);

        if (_context.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException(
                "Invoice snapshots require an active sale transaction.");
        }

        if (sale.SaleId == Guid.Empty ||
            string.IsNullOrWhiteSpace(sale.InvoiceNumber))
        {
            throw new InvalidOperationException(
                "Valid sale and invoice identifiers are required.");
        }

        if (sale.IsDeleted || sale.Status != "Completed")
        {
            throw new InvalidOperationException(
                "Only active completed sales can be captured.");
        }

        if (sale.CurrencyCode != "OMR")
        {
            throw new InvalidOperationException(
                "Unsupported invoice currency.");
        }

        if (sale.SaleItems.Count == 0)
        {
            throw new InvalidOperationException(
                "An invoice must contain at least one item.");
        }

        var previousSnapshot = await _context
            .SaleInvoiceSnapshots
            .AsNoTracking()
            .Where(x => x.SaleId == sale.SaleId)
            .OrderByDescending(x => x.RevisionNumber)
            .Include(x => x.Items)
            .FirstOrDefaultAsync(cancellationToken);

        if (isNewSale && previousSnapshot != null)
        {
            throw new InvalidOperationException(
                "An invoice snapshot already exists for this sale.");
        }

        var snapshot = previousSnapshot == null
            ? await CreateInitialSnapshotAsync(
                sale,
                isNewSale,
                cancellationToken)
            : CreateRevision(previousSnapshot);

        if (previousSnapshot != null &&
            sale.VATAmount > 0m &&
            string.IsNullOrWhiteSpace(snapshot.CompanyVATIN))
        {
            throw new InvalidOperationException(
                "A taxable invoice revision requires a valid " +
                "company VATIN in the original invoice snapshot.");
        }

        snapshot.SaleInvoiceSnapshotId = Guid.NewGuid();

        snapshot.SaleId = sale.SaleId;

        snapshot.RevisionNumber = previousSnapshot == null
            ? 1
            : checked(previousSnapshot.RevisionNumber + 1);

        snapshot.CapturedAtUtc = DateTime.UtcNow;

        snapshot.InvoiceNumber = sale.InvoiceNumber;

        snapshot.SaleDate = sale.SaleDate;

        snapshot.CurrencyCode = sale.CurrencyCode;

        snapshot.SubTotal = sale.SubTotal;

        snapshot.DiscountAmount = sale.DiscountAmount;

        snapshot.LabourCharge = sale.LabourCharge;

        snapshot.VATAmount = sale.VATAmount;

        snapshot.GrandTotal = sale.GrandTotal;

        snapshot.Notes = sale.Notes;

        if (previousSnapshot == null ||
            previousSnapshot.CustomerId != sale.CustomerId)
        {
            await CaptureCustomerAsync(
                snapshot,
                sale.CustomerId,
                cancellationToken);
        }

        var payments = await _context.SalePayments
            .AsNoTracking()
            .Where(x => x.SaleId == sale.SaleId)
            .Select(x => new
            {
                x.Amount,
                x.PaymentMethod
            })
            .ToListAsync(cancellationToken);

        snapshot.AmountPaid = payments.Sum(x => x.Amount);

        if (snapshot.AmountPaid > snapshot.GrandTotal)
        {
            throw new InvalidOperationException(
                "Recorded payments exceed the invoice total.");
        }

        snapshot.BalanceDue =
            snapshot.GrandTotal - snapshot.AmountPaid;

        var paymentMethods = payments
            .Select(x => x.PaymentMethod)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToArray();

        snapshot.PaymentMethods = paymentMethods.Length == 0
            ? null
            : string.Join(", ", paymentMethods);

        snapshot.PreviousBalance =
            await GetPreviousBalanceAsync(
                sale,
                cancellationToken);

        snapshot.CustomerBalance =
            snapshot.PreviousBalance +
            snapshot.BalanceDue;

        await CaptureItemsAsync(
            snapshot,
            sale,
            previousSnapshot,
            cancellationToken);

        ValidateFinancialAmounts(snapshot);

        _context.SaleInvoiceSnapshots.Add(snapshot);
    }

    private async Task<SaleInvoiceSnapshot>
        CreateInitialSnapshotAsync(
            Sale sale,
            bool isNewSale,
            CancellationToken cancellationToken)
    {
        var companies = await _context.CompanySettings
            .AsNoTracking()
            .Take(2)
            .ToListAsync(cancellationToken);

        if (companies.Count > 1)
        {
            throw new InvalidOperationException(
                "Multiple company settings records exist.");
        }

        var company = companies.SingleOrDefault()
            ?? new CompanySettings();

        if (isNewSale &&
            (sale.VATAmount > 0m ||
             sale.SaleItems.Any(x => x.VATRate > 0m)) &&
            string.IsNullOrWhiteSpace(company.VATIN))
        {
            throw new InvalidOperationException(
                "Company VATIN is required before creating a taxable sale. " +
                "Please update the company settings.");
        }

        var invoiceSettings = await _context.InvoiceSettings
            .AsNoTracking()
            .Take(2)
            .ToListAsync(cancellationToken);

        if (invoiceSettings.Count > 1)
        {
            throw new InvalidOperationException(
                "Multiple invoice settings records exist.");
        }

        var settings = invoiceSettings.SingleOrDefault()
            ?? new InvoiceSettings();

        byte[]? logo = null;

        if (!string.IsNullOrWhiteSpace(company.LogoPath))
        {
            logo = await _logoService.GetAsync(
                cancellationToken);

            if (logo == null || logo.Length == 0)
            {
                throw new InvalidOperationException(
                    "The configured company logo is unavailable.");
            }
        }

        return new SaleInvoiceSnapshot
        {
            IsLegacyReconstruction = !isNewSale,

            CompanyName = company.CompanyName,

            ArabicCompanyName =
                company.ArabicCompanyName,

            CompanyPhone1 = company.Phone1,

            CompanyPhone2 = company.Phone2,

            CompanyEmail = company.Email,

            CompanyCRNumber = company.CRNumber,

            CompanyVATIN = company.VATIN,

            CompanyPOBox = company.POBox,

            CompanyPostalCode = company.PostalCode,

            CompanyAddressLine1 = company.AddressLine1,

            CompanyAddressLine2 = company.AddressLine2,

            CompanyCity = company.City,

            CompanyCountry = company.Country,

            CompanyLogo = logo,

            BankName = company.BankName,

            BankAccountNumber =
                company.BankAccountNumber,

            BankAccountHolderName =
                company.BankAccountHolderName,

            InvoiceTitle = settings.InvoiceTitle,

            PaperSize = settings.PaperSize,

            ShowCompanyLogo = settings.ShowCompanyLogo,

            ShowVAT = settings.ShowVAT,

            ShowCustomerDetails =
                settings.ShowCustomerDetails,

            ShowPaymentDetails =
                settings.ShowPaymentDetails,

            ShowStoreLocation =
                settings.ShowStoreLocation,

            ShowCRNumber = settings.ShowCRNumber,

            ShowVATIN = settings.ShowVATIN,

            ShowProductCode = settings.ShowProductCode,

            ShowBarcode = settings.ShowBarcode,

            ShowCashierName = settings.ShowCashierName,

            ShowBankDetails = settings.ShowBankDetails,

            ShowAmountInWords =
                settings.ShowAmountInWords,

            ShowCustomerBalance =
                settings.ShowCustomerBalance,

            TermsAndConditions =
                settings.TermsAndConditions,

            FooterText = settings.FooterText
        };
    }

    private static SaleInvoiceSnapshot CreateRevision(
        SaleInvoiceSnapshot previous)
    {
        return new SaleInvoiceSnapshot
        {
            IsLegacyReconstruction =
                previous.IsLegacyReconstruction,

            CompanyName = previous.CompanyName,

            ArabicCompanyName =
                previous.ArabicCompanyName,

            CompanyPhone1 = previous.CompanyPhone1,

            CompanyPhone2 = previous.CompanyPhone2,

            CompanyEmail = previous.CompanyEmail,

            CompanyCRNumber = previous.CompanyCRNumber,

            CompanyVATIN = previous.CompanyVATIN,

            CompanyPOBox = previous.CompanyPOBox,

            CompanyPostalCode = previous.CompanyPostalCode,

            CompanyAddressLine1 =
                previous.CompanyAddressLine1,

            CompanyAddressLine2 =
                previous.CompanyAddressLine2,

            CompanyCity = previous.CompanyCity,

            CompanyCountry = previous.CompanyCountry,

            CompanyLogo = previous.CompanyLogo?.ToArray(),

            BankName = previous.BankName,

            BankAccountNumber =
                previous.BankAccountNumber,

            BankAccountHolderName =
                previous.BankAccountHolderName,

            CustomerId = previous.CustomerId,

            CustomerName = previous.CustomerName,

            CustomerMobileNumber =
                previous.CustomerMobileNumber,

            CustomerEmail = previous.CustomerEmail,

            CustomerAddress = previous.CustomerAddress,

            CustomerVATIN = previous.CustomerVATIN,

            InvoiceTitle = previous.InvoiceTitle,

            PaperSize = previous.PaperSize,

            ShowCompanyLogo = previous.ShowCompanyLogo,

            ShowVAT = previous.ShowVAT,

            ShowCustomerDetails =
                previous.ShowCustomerDetails,

            ShowPaymentDetails =
                previous.ShowPaymentDetails,

            ShowStoreLocation =
                previous.ShowStoreLocation,

            ShowCRNumber = previous.ShowCRNumber,

            ShowVATIN = previous.ShowVATIN,

            ShowProductCode = previous.ShowProductCode,

            ShowBarcode = previous.ShowBarcode,

            ShowCashierName = previous.ShowCashierName,

            ShowBankDetails = previous.ShowBankDetails,

            ShowAmountInWords =
                previous.ShowAmountInWords,

            ShowCustomerBalance =
                previous.ShowCustomerBalance,

            CashierName = previous.CashierName,

            TermsAndConditions =
                previous.TermsAndConditions,

            FooterText = previous.FooterText
        };
    }

    private async Task CaptureCustomerAsync(
        SaleInvoiceSnapshot snapshot,
        Guid? customerId,
        CancellationToken cancellationToken)
    {
        snapshot.CustomerId = customerId;

        if (!customerId.HasValue)
        {
            snapshot.CustomerName = "Walk-in Customer";

            snapshot.CustomerMobileNumber = null;

            snapshot.CustomerEmail = null;

            snapshot.CustomerAddress = null;

            snapshot.CustomerVATIN = null;

            return;
        }

        var customer = await _context.Customers
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.CustomerId == customerId.Value,
                cancellationToken);

        if (customer == null)
        {
            throw new InvalidOperationException(
                "The invoice customer could not be found.");
        }

        snapshot.CustomerName = customer.CustomerName;

        snapshot.CustomerMobileNumber =
            customer.MobileNumber;

        snapshot.CustomerEmail = customer.Email;

        snapshot.CustomerAddress = customer.Address;

        snapshot.CustomerVATIN = customer.VATIN;
    }

    private async Task<decimal> GetPreviousBalanceAsync(
        Sale sale,
        CancellationToken cancellationToken)
    {
        if (!sale.CustomerId.HasValue)
            return 0m;

        var otherSales = _context.Sales
            .AsNoTracking()
            .Where(x =>
                x.CustomerId == sale.CustomerId &&
                x.SaleId != sale.SaleId &&
                !x.IsDeleted &&
                x.Status == "Completed");

        var totalSales = await otherSales
            .SumAsync(
                x => (decimal?)x.GrandTotal,
                cancellationToken) ?? 0m;

        var totalPayments = await (
            from payment in _context.SalePayments.AsNoTracking()
            join otherSale in otherSales
                on payment.SaleId equals otherSale.SaleId
            select (decimal?)payment.Amount
        ).SumAsync(cancellationToken) ?? 0m;

        // Subtract in C# to preserve OMR precision.

        var balance = totalSales - totalPayments;

        if (balance < 0m)
        {
            throw new InvalidOperationException(
                "The customer account contains an invalid negative balance.");
        }

        return balance;
    }

    private async Task CaptureItemsAsync(
        SaleInvoiceSnapshot snapshot,
        Sale sale,
        SaleInvoiceSnapshot? previousSnapshot,
        CancellationToken cancellationToken)
    {
        var previousItems = previousSnapshot?.Items
            .ToDictionary(x => x.SaleItemId)
            ?? new Dictionary<Guid, SaleInvoiceItemSnapshot>();

        var productIds = sale.SaleItems
            .Select(x => x.ProductId)
            .Distinct()
            .ToArray();

        var products = previousSnapshot == null
            ? await _context.Products
                .AsNoTracking()
                .Where(x => productIds.Contains(x.ProductId))
                .Include(x => x.ProductBarcodes)
                .Include(x => x.ProductLocations)
                    .ThenInclude(x => x.StoreRoomLocation)
                .AsSplitQuery()
                .ToDictionaryAsync(
                    x => x.ProductId,
                    cancellationToken)
            : new Dictionary<Guid, Product>();

        if (previousSnapshot != null &&
            previousItems.Count != sale.SaleItems.Count)
        {
            throw new InvalidOperationException(
                "Invoice revision items do not match the original sale.");
        }

        var orderedItems = sale.SaleItems
            .OrderBy(x =>
                previousItems.TryGetValue(
                    x.SaleItemId,
                    out var previous)
                    ? previous.LineNumber
                    : int.MaxValue)
            .ThenBy(x => x.CreatedAt)
            .ThenBy(x => x.SaleItemId)
            .ToList();

        var lineNumber = 1;

        foreach (var item in orderedItems)
        {
            var invoiceItem = new SaleInvoiceItemSnapshot
            {
                SaleInvoiceItemSnapshotId = Guid.NewGuid(),

                SaleInvoiceSnapshotId =
                    snapshot.SaleInvoiceSnapshotId,

                SaleItemId = item.SaleItemId,

                ProductId = item.ProductId,

                LineNumber = lineNumber++,

                Quantity = item.Quantity,

                UnitSellingPrice = item.UnitSellingPrice,

                SubTotal =
                    item.Quantity * item.UnitSellingPrice,

                DiscountAmount = item.DiscountAmount,

                VATRate = item.VATRate,

                VATAmount = item.VATAmount,

                LineTotal = item.LineTotal
            };

            invoiceItem.TaxableAmount =
                invoiceItem.SubTotal -
                invoiceItem.DiscountAmount;

            if (previousItems.TryGetValue(
                    item.SaleItemId,
                    out var previousItem))
            {
                if (previousItem.ProductId != item.ProductId)
                {
                    throw new InvalidOperationException(
                        "The original invoice product has changed.");
                }

                invoiceItem.ProductCode =
                    previousItem.ProductCode;

                invoiceItem.ProductName =
                    previousItem.ProductName;

                invoiceItem.Brand = previousItem.Brand;

                invoiceItem.Unit = previousItem.Unit;

                invoiceItem.Barcode = previousItem.Barcode;

                invoiceItem.StoreLocation =
                    previousItem.StoreLocation;
            }
            else
            {
                if (previousSnapshot != null)
                {
                    throw new InvalidOperationException(
                        "An original invoice item is missing.");
                }

                if (!products.TryGetValue(
                        item.ProductId,
                        out var product))
                {
                    throw new InvalidOperationException(
                        $"Invoice product {item.ProductId} was not found.");
                }

                invoiceItem.ProductCode = product.ProductCode;

                invoiceItem.ProductName = product.ProductName;

                invoiceItem.Brand = product.Brand;

                invoiceItem.Unit = product.Unit;

                invoiceItem.Barcode = product.ProductBarcodes
                    .OrderByDescending(x => x.IsPrimary)
                    .ThenBy(x => x.CreatedAt)
                    .ThenBy(x => x.ProductBarcodeId)
                    .Select(x => x.Barcode)
                    .FirstOrDefault();

                invoiceItem.StoreLocation =
                    GetStoreLocation(product);
            }

            snapshot.Items.Add(invoiceItem);
        }
    }

    private static string? GetStoreLocation(Product product)
    {
        var location = product.ProductLocations
            .Where(x =>
                x.StoreRoomLocation != null &&
                x.StoreRoomLocation.IsActive &&
                !x.StoreRoomLocation.IsDeleted)
            .OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.CreatedAt)
            .ThenBy(x => x.ProductLocationId)
            .Select(x => x.StoreRoomLocation!)
            .FirstOrDefault();

        if (location == null)
            return null;

        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(location.LocationCode))
            parts.Add(location.LocationCode);

        if (!string.IsNullOrWhiteSpace(location.RackNumber))
            parts.Add($"Rack: {location.RackNumber}");

        if (!string.IsNullOrWhiteSpace(location.ShelfNumber))
            parts.Add($"Shelf: {location.ShelfNumber}");

        if (!string.IsNullOrWhiteSpace(location.BinNumber))
            parts.Add($"Bin: {location.BinNumber}");

        var result = string.Join(" | ", parts);

        if (result.Length > 500)
        {
            throw new InvalidOperationException(
                "The product location description exceeds 500 characters.");
        }

        return string.IsNullOrWhiteSpace(result)
            ? null
            : result;
    }

    private static void ValidateFinancialAmounts(
        SaleInvoiceSnapshot snapshot)
    {
        foreach (var item in snapshot.Items)
        {
            if (item.Quantity <= 0 ||
                item.UnitSellingPrice < 0m ||
                item.DiscountAmount < 0m ||
                item.TaxableAmount < 0m ||
                item.VATAmount < 0m)
            {
                throw new InvalidOperationException(
                    "The invoice contains invalid item amounts.");
            }

            if (item.TaxableAmount + item.VATAmount
                != item.LineTotal)
            {
                throw new InvalidOperationException(
                    "Invoice item amounts do not reconcile.");
            }
        }

        if (snapshot.Items.Sum(x => x.SubTotal)
            != snapshot.SubTotal)
        {
            throw new InvalidOperationException(
                "Invoice subtotal does not match sale items.");
        }

        if (snapshot.Items.Sum(x => x.DiscountAmount)
            != snapshot.DiscountAmount)
        {
            throw new InvalidOperationException(
                "Invoice discount does not match sale items.");
        }

        if (snapshot.Items.Sum(x => x.VATAmount)
            != snapshot.VATAmount)
        {
            throw new InvalidOperationException(
                "Invoice VAT does not match sale items.");
        }

        var expectedTotal =
            snapshot.SubTotal -
            snapshot.DiscountAmount +
            snapshot.LabourCharge +
            snapshot.VATAmount;

        if (expectedTotal != snapshot.GrandTotal)
        {
            throw new InvalidOperationException(
                "Invoice grand total does not reconcile.");
        }

        if (snapshot.AmountPaid < 0m ||
            snapshot.BalanceDue < 0m ||
            snapshot.PreviousBalance < 0m)
        {
            throw new InvalidOperationException(
                "The invoice contains invalid payment balances.");
        }
    }
}