
using AutoGarage.Application.Features.Purchases;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Features.Purchases;

public sealed class PurchaseService : IPurchaseService
{
    private readonly IPurchaseRepository _repository;

    public PurchaseService(IPurchaseRepository repository)
    {
        _repository = repository;
    }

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

        if (fromDate.HasValue && toDate.HasValue &&
            fromDate.Value.Date > toDate.Value.Date)
        {
            throw new ArgumentException(
                "From date cannot be later than To date.");
        }

        var result = await _repository.GetAllAsync(
            search,
            supplierId,
            fromDate,
            toDate,
            page,
            pageSize,
            cancellationToken);

        return new PurchasePagedResponse
        {
            Items = result.Items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task<PurchaseResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("A valid purchase ID is required.");

        var purchase = await _repository.GetByIdAsync(
            id,
            cancellationToken);

        return purchase is null ? null : Map(purchase);
    }

    public async Task<PurchaseResponse> CreateAsync(
        PurchaseCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.SupplierId == Guid.Empty)
            throw new ArgumentException("A valid supplier is required.");

        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException(
                "At least one purchase item is required.");

        if (request.Items.Any(x => x is null))
            throw new ArgumentException(
                "Purchase items cannot contain null values.");

        if (request.Items.Any(x => x.ProductId == Guid.Empty))
            throw new ArgumentException(
                "Every purchase item must have a valid product.");

        if (request.Items.GroupBy(x => x.ProductId).Any(g => g.Count() > 1))
            throw new ArgumentException(
                "A product can appear only once per purchase.");

        if (request.PurchaseDate == default)
            throw new ArgumentException("Purchase date is required.");

        if (request.PurchaseDate > DateTime.UtcNow.AddMinutes(5))
            throw new ArgumentException(
                "Purchase date cannot be in the future.");

        if (request.DiscountAmount < 0m)
            throw new ArgumentException(
                "Discount cannot be negative.");

        if (request.Items.Any(x =>
                x.Quantity <= 0 ||
                x.UnitCost < 0m ||
                x.VATRate < 0m ||
                x.VATRate > 100m))
        {
            throw new ArgumentException(
                "Quantity, unit cost, or VAT rate is invalid.");
        }

        var supplier = await _repository.GetActiveSupplierAsync(
            request.SupplierId,
            cancellationToken);

        if (supplier is null)
            throw new ArgumentException(
                "The selected supplier does not exist or is inactive.");

        var productIds = request.Items
            .Select(x => x.ProductId)
            .Distinct()
            .ToArray();

        var products = await _repository.GetActiveProductsByIdsAsync(
            productIds,
            cancellationToken);

        if (products.Count != productIds.Length)
            throw new ArgumentException(
                "One or more products do not exist or are inactive.");

        var now = DateTime.UtcNow;

        var purchase = new Purchase
        {
            PurchaseId = Guid.NewGuid(),
            PurchaseNumber =
                $"PUR-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            SupplierId = supplier.SupplierId,
            PurchaseDate = request.PurchaseDate,
            CurrencyCode = "OMR",
            DiscountAmount = RoundMoney(request.DiscountAmount),
            Notes = Clean(request.Notes),
            Status = "Received",
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var item in request.Items)
        {
            var product = products[item.ProductId];

            // The product controls whether VAT applies.
            var vatRate = product.VATApplicable
                ? item.VATRate
                : 0m;

            var unitCost = RoundMoney(item.UnitCost);
            var lineSubtotal = RoundMoney(unitCost * item.Quantity);
            var lineVat = RoundMoney(lineSubtotal * vatRate / 100m);

            purchase.PurchaseItems.Add(new PurchaseItem
            {
                PurchaseItemId = Guid.NewGuid(),
                PurchaseId = purchase.PurchaseId,
                ProductId = product.ProductId,
                Quantity = item.Quantity,
                UnitCost = unitCost,
                VATRate = vatRate,
                VATAmount = lineVat,
                LineTotal = RoundMoney(lineSubtotal + lineVat),
                CreatedAt = now
            });
        }

        purchase.SubTotal = RoundMoney(
            purchase.PurchaseItems.Sum(
                x => x.Quantity * x.UnitCost));

        if (purchase.DiscountAmount > purchase.SubTotal)
            throw new ArgumentException(
                "Discount cannot exceed the subtotal.");

        purchase.VATAmount = RoundMoney(
            purchase.PurchaseItems.Sum(x => x.VATAmount));

        purchase.GrandTotal = RoundMoney(
            purchase.SubTotal
            - purchase.DiscountAmount
            + purchase.VATAmount);

        var saved = await _repository.CreateAndReceiveAsync(
            purchase,
            cancellationToken);

        if (saved is null)
            throw new InvalidOperationException(
                "The purchase could not be created.");

        return Map(saved);
    }

    private static PurchaseResponse Map(Purchase purchase)
    {
        return new PurchaseResponse
        {
            PurchaseId = purchase.PurchaseId,
            PurchaseNumber = purchase.PurchaseNumber,
            SupplierId = purchase.SupplierId,
            SupplierName = purchase.Supplier?.CompanyName ?? string.Empty,
            PurchaseDate = purchase.PurchaseDate,
            CurrencyCode = purchase.CurrencyCode,
            SubTotal = purchase.SubTotal,
            DiscountAmount = purchase.DiscountAmount,
            VATAmount = purchase.VATAmount,
            GrandTotal = purchase.GrandTotal,
            Notes = purchase.Notes,
            Status = purchase.Status,
            Items = purchase.PurchaseItems
                .Select(item => new PurchaseItemResponse
                {
                    PurchaseItemId = item.PurchaseItemId,
                    ProductId = item.ProductId,
                    ProductCode = item.Product?.ProductCode ?? string.Empty,
                    ProductName = item.Product?.ProductName ?? string.Empty,
                    Unit = item.Product?.Unit ?? string.Empty,
                    Quantity = item.Quantity,
                    UnitCost = item.UnitCost,
                    VATRate = item.VATRate,
                    VATAmount = item.VATAmount,
                    LineTotal = item.LineTotal
                })
                .ToList()
        };
    }

    public async Task<PurchaseResponse?> UpdateAsync(
    Guid id,
    PurchaseUpdateRequest request,
    CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Invalid purchase ID.");

        if (request is null)
            throw new ArgumentException("Purchase request is required.");

        if (request.SupplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.");

        if (request.PurchaseDate == default ||
            request.PurchaseDate > DateTime.UtcNow)
            throw new ArgumentException("Invalid purchase date.");

        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("At least one purchase item is required.");

        if (request.DiscountAmount < 0)
            throw new ArgumentException("Discount cannot be negative.");

        if (request.Items.Any(x => x is null))
            throw new ArgumentException("Invalid purchase item.");

        if (request.Items.Any(x => x.ProductId == Guid.Empty))
            throw new ArgumentException("Invalid product ID.");

        if (request.Items.Any(x => x.Quantity <= 0))
            throw new ArgumentException("Quantity must be greater than zero.");

        if (request.Items.Any(x => x.UnitCost < 0))
            throw new ArgumentException("Unit cost cannot be negative.");

        if (request.Items.Any(x => x.VATRate < 0 || x.VATRate > 100))
            throw new ArgumentException("VAT rate must be between 0 and 100.");

        if (request.Items.Select(x => x.ProductId).Distinct().Count()
            != request.Items.Count)
            throw new ArgumentException("Duplicate products are not allowed.");

        var supplier = await _repository.GetActiveSupplierAsync(
            request.SupplierId,
            cancellationToken);

        if (supplier is null)
            throw new ArgumentException("Supplier does not exist or is inactive.");

        var productIds = request.Items
            .Select(x => x.ProductId)
            .ToArray();

        var products = await _repository.GetActiveProductsByIdsAsync(
            productIds,
            cancellationToken);

        if (products.Count != productIds.Length)
            throw new ArgumentException("One or more products do not exist or are inactive.");

        var subTotal = request.Items.Sum(x => x.Quantity * x.UnitCost);

        if (request.DiscountAmount > subTotal)
            throw new ArgumentException("Discount cannot exceed subtotal.");

        var updatedItems = new List<PurchaseItem>();
        decimal vatTotal = 0;

        foreach (var item in request.Items)
        {
            var product = products[item.ProductId];

            var lineSubTotal = item.Quantity * item.UnitCost;

            var discountShare = subTotal == 0
                ? 0
                : RoundMoney(
                    request.DiscountAmount * lineSubTotal / subTotal);

            var taxableAmount = lineSubTotal - discountShare;

            var vatAmount = product.VATApplicable
                ? RoundMoney(taxableAmount * item.VATRate / 100)
                : 0;

            vatTotal += vatAmount;

            updatedItems.Add(new PurchaseItem
            {
                PurchaseItemId = Guid.NewGuid(),
                ProductId = item.ProductId,
                Quantity = item.Quantity,
                UnitCost = item.UnitCost,
                VATRate = item.VATRate,
                VATAmount = vatAmount,
                LineTotal = RoundMoney(taxableAmount + vatAmount),
                CreatedAt = DateTime.UtcNow
            });
        }

        var updatedPurchase = new Purchase
        {
            PurchaseId = id,
            SupplierId = request.SupplierId,
            PurchaseDate = request.PurchaseDate,
            CurrencyCode = "OMR",
            SubTotal = RoundMoney(subTotal),
            DiscountAmount = RoundMoney(request.DiscountAmount),
            VATAmount = RoundMoney(vatTotal),
            GrandTotal = RoundMoney(
                subTotal - request.DiscountAmount + vatTotal),
            Notes = Clean(request.Notes),
            Status = "Received",
            UpdatedAt = DateTime.UtcNow,
            PurchaseItems = updatedItems
        };

        var purchase = await _repository.UpdateAsync(
            id,
            updatedPurchase,
            cancellationToken);

        return purchase is null ? null : Map(purchase);
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Invalid purchase ID.");

        return await _repository.DeleteAsync(id, cancellationToken);
    }

    public async Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Invalid purchase ID.");

        return await _repository.RestoreAsync(id, cancellationToken);
    }

    private static decimal RoundMoney(decimal amount)
    {
        return decimal.Round(
            amount,
            3,
            MidpointRounding.AwayFromZero);
    }

    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
