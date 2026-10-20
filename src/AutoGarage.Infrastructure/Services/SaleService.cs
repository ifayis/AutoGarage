
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Features.Sales;

public sealed class SaleService : ISaleService
{
    private readonly ISaleRepository _repository;

    public SaleService(ISaleRepository repository)
    {
        _repository = repository;
    }

    public async Task<SalePagedResponse> GetAllAsync(
        string? search,
        DateTime? fromDate,
        DateTime? toDate,
        string? status,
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
            search, fromDate, toDate, status,
            page, pageSize, cancellationToken);

        return new SalePagedResponse
        {
            Items = result.Items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task<SaleResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var sale = await _repository.GetByIdAsync(id, cancellationToken);
        return sale is null ? null : Map(sale);
    }

    public async Task<SaleResponse> CreateDraftAsync(
        SaleCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("Add at least one item to the sale.");

        if (request.Items.Any(x => x.ProductId == Guid.Empty))
            throw new ArgumentException("Every item must have a valid product.");

        if (request.Items.GroupBy(x => x.ProductId).Any(g => g.Count() > 1))
            throw new ArgumentException(
                "A product can only appear once in a sale. Combine its quantity.");

        if (request.Items.Any(x => x.Quantity <= 0))
            throw new ArgumentException("Quantity must be greater than zero.");

        if (request.Items.Any(x =>
                x.UnitSellingPrice < 0 ||
                x.DiscountAmount < 0 ||
                x.DiscountAmount > x.UnitSellingPrice * x.Quantity))
        {
            throw new ArgumentException(
                "Check the selling price and item discount.");
        }

        if (request.Items.Any(x => x.VATRate < 0 || x.VATRate > 100))
            throw new ArgumentException("VAT rate must be between 0 and 100.");

        if (request.DiscountAmount < 0 || request.LabourCharge < 0)
            throw new ArgumentException(
                "Sale discount and labour charge cannot be negative.");

        if (request.SaleDate.HasValue &&
            request.SaleDate.Value > DateTime.Now.AddMinutes(5))
        {
            throw new ArgumentException("Sale date cannot be in the future.");
        }

        if (request.CustomerId.HasValue)
        {
            if (request.CustomerId.Value == Guid.Empty ||
                !await _repository.CustomerExistsAsync(
                    request.CustomerId.Value, cancellationToken))
            {
                throw new ArgumentException("The selected customer was not found.");
            }
        }

        var productIds = request.Items.Select(x => x.ProductId).ToArray();

        var products = await _repository.GetActiveProductsByIdsAsync(
            productIds, cancellationToken);

        if (products.Count != productIds.Length)
            throw new ArgumentException(
                "One or more products do not exist or are inactive.");

        var sale = new Sale
        {
            SaleId = Guid.NewGuid(),
            InvoiceNumber = $"INV-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid():N}"[..23]
                .ToUpperInvariant(),
            CustomerId = request.CustomerId,
            SaleDate = request.SaleDate ?? DateTime.Now,
            CurrencyCode = "OMR",
            DiscountAmount = RoundMoney(request.DiscountAmount),
            LabourCharge = RoundMoney(request.LabourCharge),
            Notes = request.Notes?.Trim(),
            Status = "Draft",
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        foreach (var item in request.Items)
        {
            var product = products[item.ProductId];

            var vatRate = product.VATApplicable ? item.VATRate : 0m;
            var itemDiscount = RoundMoney(item.DiscountAmount);
            var taxableAmount = RoundMoney(
                item.UnitSellingPrice * item.Quantity - itemDiscount);

            var vatAmount = RoundMoney(taxableAmount * vatRate / 100m);

            sale.SaleItems.Add(new SaleItem
            {
                SaleItemId = Guid.NewGuid(),
                ProductId = item.ProductId,
                Quantity = item.Quantity,
                UnitSellingPrice = RoundMoney(item.UnitSellingPrice),
                DiscountAmount = itemDiscount,
                VATRate = vatRate,
                VATAmount = vatAmount,
                LineTotal = RoundMoney(taxableAmount + vatAmount),
                CostOfGoodsSold = 0m,
                GrossProfit = 0m,
                CreatedAt = DateTime.Now
            });
        }

        sale.SubTotal = RoundMoney(
            sale.SaleItems.Sum(x => x.UnitSellingPrice * x.Quantity));

        var itemDiscountTotal = sale.SaleItems.Sum(x => x.DiscountAmount);
        var totalDiscount = RoundMoney(itemDiscountTotal + sale.DiscountAmount);

        if (totalDiscount > sale.SubTotal)
            throw new ArgumentException(
                "Total discounts cannot exceed the sale subtotal.");

        // VAT is recalculated after distributing the overall sale discount
        // proportionally across the item taxable amounts.
        var remainingSaleDiscount = sale.DiscountAmount;
        var eligibleSubtotal = sale.SubTotal - itemDiscountTotal;

        for (var i = 0; i < sale.SaleItems.Count; i++)
        {
            var item = sale.SaleItems.ElementAt(i);
            var beforeSaleDiscount = item.UnitSellingPrice * item.Quantity
                                     - item.DiscountAmount;

            var allocatedDiscount = i == sale.SaleItems.Count - 1
                ? remainingSaleDiscount
                : eligibleSubtotal <= 0m
                    ? 0m
                    : RoundMoney(
                        sale.DiscountAmount * beforeSaleDiscount / eligibleSubtotal);

            allocatedDiscount = Math.Clamp(
                allocatedDiscount, 0m, Math.Max(0m, remainingSaleDiscount));

            remainingSaleDiscount = RoundMoney(
                remainingSaleDiscount - allocatedDiscount);

            var taxableAmount = RoundMoney(
                beforeSaleDiscount - allocatedDiscount);

            item.VATAmount = RoundMoney(
                taxableAmount * item.VATRate / 100m);

            item.LineTotal = RoundMoney(taxableAmount + item.VATAmount);
        }

        sale.VATAmount = RoundMoney(sale.SaleItems.Sum(x => x.VATAmount));

        sale.GrandTotal = RoundMoney(
            sale.SubTotal
            - totalDiscount
            + sale.LabourCharge
            + sale.VATAmount);

        if (sale.GrandTotal < 0m)
            throw new ArgumentException("Sale total cannot be negative.");

        await _repository.AddAsync(sale, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        var created = await _repository.GetByIdAsync(
            sale.SaleId, cancellationToken);

        return Map(created ?? sale);
    }

    public async Task<SaleResponse?> CompleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var sale = await _repository.CompleteAsync(id, cancellationToken);
        return sale is null ? null : Map(sale);
    }

    public async Task<SaleResponse?> AddPaymentAsync(
        Guid id,
        SalePaymentCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Amount <= 0m)
            throw new ArgumentException("Payment amount must be greater than zero.");

        var method = request.PaymentMethod?.Trim();

        if (string.IsNullOrWhiteSpace(method) || method.Length > 50)
            throw new ArgumentException("Provide a valid payment method.");

        if (request.PaymentReference?.Length > 150)
            throw new ArgumentException("Payment reference is too long.");

        var payment = new SalePayment
        {
            SalePaymentId = Guid.NewGuid(),
            SaleId = id,
            PaymentMethod = method,
            Amount = RoundMoney(request.Amount),
            PaymentReference = request.PaymentReference?.Trim(),
            Notes = request.Notes?.Trim(),
            PaidAt = DateTime.Now,
            CreatedAt = DateTime.Now
        };

        var sale = await _repository.AddPaymentAsync(
            id, payment, cancellationToken);

        return sale is null ? null : Map(sale);
    }

    private static decimal RoundMoney(decimal amount) =>
        Math.Round(amount, 3, MidpointRounding.AwayFromZero);

    private static SaleResponse Map(Sale sale)
    {
        var amountPaid = sale.Payments.Sum(x => x.Amount);

        return new SaleResponse
        {
            SaleId = sale.SaleId,
            InvoiceNumber = sale.InvoiceNumber,
            CustomerId = sale.CustomerId,
            // CustomerName is left unset until the actual Customer entity
            // name property is confirmed.
            SaleDate = sale.SaleDate,
            CurrencyCode = sale.CurrencyCode,
            SubTotal = sale.SubTotal,
            DiscountAmount = sale.DiscountAmount,
            LabourCharge = sale.LabourCharge,
            VATAmount = sale.VATAmount,
            GrandTotal = sale.GrandTotal,
            CostOfGoodsSold = sale.CostOfGoodsSold,
            GrossProfit = sale.GrossProfit,
            AmountPaid = amountPaid,
            Status = sale.Status,
            Notes = sale.Notes,
            Items = sale.SaleItems.Select(item => new SaleItemResponse
            {
                SaleItemId = item.SaleItemId,
                ProductId = item.ProductId,
                ProductCode = item.Product?.ProductCode ?? string.Empty,
                ProductName = item.Product?.ProductName ?? string.Empty,
                Unit = item.Product?.Unit ?? string.Empty,
                Quantity = item.Quantity,
                UnitSellingPrice = item.UnitSellingPrice,
                DiscountAmount = item.DiscountAmount,
                VATRate = item.VATRate,
                VATAmount = item.VATAmount,
                LineTotal = item.LineTotal,
                CostOfGoodsSold = item.CostOfGoodsSold,
                GrossProfit = item.GrossProfit
            }).ToList()
        };
    }
}
