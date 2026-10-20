
using AutoGarage.Application.Features.Purchases;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class PurchaseService : IPurchaseService
{
    private readonly IPurchaseRepository _repository;

    public PurchaseService(IPurchaseRepository repository)
        => _repository = repository;

    public async Task<PurchasePagedResponse> GetAllAsync(
        string? search,
        Guid? supplierId,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var (purchases, totalCount) = await _repository.GetAllAsync(
            search, supplierId, fromDate, toDate,
            page, pageSize, cancellationToken);

        return new PurchasePagedResponse
        {
            Items = purchases.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<PurchaseResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _repository.GetByIdAsync(
            id, cancellationToken);

        return purchase is null ? null : Map(purchase);
    }

    public async Task<PurchaseResponse> CreateDraftAsync(
        PurchaseCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException(
                "At least one purchase item is required.");

        if (request.Items.GroupBy(x => x.ProductId)
            .Any(g => g.Count() > 1))
        {
            throw new ArgumentException(
                "A product can appear only once per purchase. " +
                "Combine its quantities.");
        }

        if (request.PurchaseDate == default)
            throw new ArgumentException("Purchase date is required.");

        if (request.DiscountAmount < 0)
            throw new ArgumentException(
                "Discount cannot be negative.");

        if (request.Items.Any(x =>
                x.ProductId == Guid.Empty ||
                x.Quantity <= 0 ||
                x.UnitCost < 0 ||
                x.VATRate < 0 ||
                x.VATRate > 100))
        {
            throw new ArgumentException(
                "Product, quantity, unit cost, or VAT values are invalid.");
        }

        var supplier = await _repository.GetActiveSupplierAsync(
            request.SupplierId, cancellationToken);

        if (supplier is null)
            throw new ArgumentException(
                "The selected supplier does not exist or is inactive.");

        var productIds = request.Items
            .Select(x => x.ProductId)
            .Distinct()
            .ToArray();

        var products = await _repository.GetActiveProductsByIdsAsync(
            productIds, cancellationToken);

        if (products.Count != productIds.Length)
            throw new ArgumentException(
                "One or more selected products do not exist or are inactive.");

        var now = DateTime.UtcNow;

        var purchase = new Purchase
        {
            PurchaseId = Guid.NewGuid(),
            PurchaseNumber =
                $"PUR-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            SupplierId = supplier.SupplierId,
            PurchaseDate = request.PurchaseDate,
            SupplierInvoiceNo = Clean(request.SupplierInvoiceNo),
            CurrencyCode = "OMR",
            DiscountAmount = RoundMoney(request.DiscountAmount),
            Notes = Clean(request.Notes),
            Status = "Draft",
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var item in request.Items)
        {
            var product = products[item.ProductId];

            // VAT is zero when the product is not VAT-applicable.
            // VATRate is a percentage: 5 means 5%.
            var vatRate = product.VATApplicable
                ? item.VATRate
                : 0m;

            // Calculate and round VAT for ONE piece/pair first.
            var unitVat = RoundMoney(
                item.UnitCost * vatRate / 100m);

            // Multiply the rounded unit VAT by the whole-number quantity.
            var lineVat = RoundMoney(
                unitVat * item.Quantity);

            var lineSubtotal = RoundMoney(
                item.UnitCost * item.Quantity);

            var lineTotal = RoundMoney(
                lineSubtotal + lineVat);

            purchase.PurchaseItems.Add(new PurchaseItem
            {
                PurchaseItemId = Guid.NewGuid(),
                PurchaseId = purchase.PurchaseId,
                ProductId = item.ProductId,
                Quantity = item.Quantity,
                UnitCost = item.UnitCost,
                VATRate = vatRate,
                VATAmount = lineVat,
                LineTotal = lineTotal,
                CreatedAt = now
            });
        }

        // Sum item subtotals, excluding VAT.
        purchase.SubTotal = RoundMoney(
            purchase.PurchaseItems.Sum(
                x => x.Quantity * x.UnitCost));

        if (purchase.DiscountAmount > purchase.SubTotal)
        {
            throw new ArgumentException(
                "Discount cannot exceed the subtotal.");
        }

        // Sum VAT already calculated per unit and per line.
        purchase.VATAmount = RoundMoney(
            purchase.PurchaseItems.Sum(x => x.VATAmount));

        purchase.GrandTotal = RoundMoney(
            purchase.SubTotal
            - purchase.DiscountAmount
            + purchase.VATAmount);

        await _repository.AddAsync(purchase, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        var saved = await _repository.GetByIdAsync(
            purchase.PurchaseId, cancellationToken)
            ?? throw new InvalidOperationException(
                "The purchase was saved but could not be reloaded.");

        return Map(saved);
    }

    public async Task<PurchaseResponse?> ReceiveAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _repository.ReceiveAsync(
            id, cancellationToken);

        return purchase is null ? null : Map(purchase);
    }

    private static decimal RoundMoney(decimal amount) =>
        decimal.Round(
            amount,
            3,
            MidpointRounding.AwayFromZero);

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static PurchaseResponse Map(Purchase x) => new()
    {
        PurchaseId = x.PurchaseId,
        PurchaseNumber = x.PurchaseNumber,
        SupplierId = x.SupplierId,
        SupplierName = x.Supplier?.CompanyName ?? string.Empty,
        PurchaseDate = x.PurchaseDate,
        SupplierInvoiceNo = x.SupplierInvoiceNo,
        CurrencyCode = x.CurrencyCode,
        SubTotal = x.SubTotal,
        DiscountAmount = x.DiscountAmount,
        VATAmount = x.VATAmount,
        GrandTotal = x.GrandTotal,
        Notes = x.Notes,
        Status = x.Status,
        Items = x.PurchaseItems.Select(i => new PurchaseItemResponse
        {
            PurchaseItemId = i.PurchaseItemId,
            ProductId = i.ProductId,
            ProductCode = i.Product?.ProductCode ?? string.Empty,
            ProductName = i.Product?.ProductName ?? string.Empty,
            Unit = i.Product?.Unit ?? string.Empty,
            Quantity = i.Quantity,
            UnitCost = i.UnitCost,
            VATRate = i.VATRate,
            VATAmount = i.VATAmount,
            LineTotal = i.LineTotal
        }).ToList()
    };
}
