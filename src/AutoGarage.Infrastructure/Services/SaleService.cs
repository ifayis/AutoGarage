
using AutoGarage.Application.Features.Sales;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Features.Sales;

public sealed class SaleService : ISaleService
{
    private readonly ISaleRepository _repository;

    private readonly IVatSettingsService _vatSettingsService;

    public SaleService(
        ISaleRepository repository,
        IVatSettingsService vatSettingsService)
    {
        _repository = repository;

        _vatSettingsService = vatSettingsService;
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
        page = Math.Clamp(page, 1, 1_000_000);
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
        if (id == Guid.Empty)
            throw new ArgumentException("Sale ID cannot be empty.");

        var sale = await _repository.GetByIdAsync(id, cancellationToken);

        return sale is null ? null : Map(sale);
    }

    public async Task<SaleResponse> CreateAsync(
        SaleCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("Add at least one item to the sale.");

        if (request.Items.Any(x => x.ProductId == Guid.Empty))
            throw new ArgumentException(
                "Every sale item must have a valid product ID.");

        if (request.Items.Any(x => x.Quantity <= 0))
            throw new ArgumentException(
                "Quantity must be greater than zero.");

        if (request.Items.GroupBy(x => x.ProductId).Any(g => g.Count() > 1))
            throw new ArgumentException(
                "A product can only appear once in a sale. Combine its quantity.");

        if (request.DiscountAmount < 0m)
            throw new ArgumentException(
                "Invoice discount cannot be negative.");

        if (request.LabourCharge < 0m)
            throw new ArgumentException(
                "Labour charge cannot be negative.");

        if (request.SaleDate.HasValue &&
            request.SaleDate.Value > DateTime.Now.AddMinutes(5))
        {
            throw new ArgumentException(
                "Sale date cannot be in the future.");
        }

        if (request.Notes?.Length > 1000)
            throw new ArgumentException("Notes cannot exceed 1000 characters.");

        if (request.CustomerId.HasValue)
        {
            if (request.CustomerId.Value == Guid.Empty ||
                !await _repository.CustomerExistsAsync(
                    request.CustomerId.Value, cancellationToken))
            {
                throw new ArgumentException(
                    "The selected customer was not found or is inactive.");
            }
        }

        var productIds = request.Items
            .Select(x => x.ProductId)
            .ToArray();

        var products = await _repository.GetActiveProductsByIdsAsync(
            productIds, cancellationToken);

        if (products.Count != productIds.Length)
        {
            throw new ArgumentException(
                "One or more products do not exist or are inactive.");
        }

        var now = DateTime.Now;

        var saleDate = request.SaleDate
            ?? DateTimeOffset.UtcNow
                .ToOffset(TimeSpan.FromHours(4))
                .DateTime;

        var effectiveVatRate =
            await _vatSettingsService.GetEffectiveVatRateAsync(
                saleDate,
                cancellationToken);

        var sale = new Sale
        {
            SaleId = Guid.NewGuid(),
            InvoiceNumber = string.Empty,
            CustomerId = request.CustomerId,
            SaleDate = saleDate,
            CurrencyCode = "OMR",
            DiscountAmount = RoundMoney(request.DiscountAmount),
            LabourCharge = RoundMoney(request.LabourCharge),
            Notes = string.IsNullOrWhiteSpace(request.Notes)
                ? null
                : request.Notes.Trim(),
            Status = "Completed",
            CreatedAt = now,
            UpdatedAt = now,
            IsDeleted = false
        };

        foreach (var requestedItem in request.Items)
        {
            var product = products[requestedItem.ProductId];

            if (product.SellingPrice < 0m)
            {
                throw new InvalidOperationException(
                    $"Product '{product.ProductName}' has an invalid selling price.");
            }

            var unitPrice = RoundMoney(product.SellingPrice);
            var vatRate = product.VATApplicable ? effectiveVatRate : 0m;

            sale.SaleItems.Add(new SaleItem
            {
                SaleItemId = Guid.NewGuid(),
                SaleId = sale.SaleId,
                ProductId = product.ProductId,
                Quantity = requestedItem.Quantity,
                UnitSellingPrice = unitPrice,
                DiscountAmount = 0m,
                VATRate = vatRate,
                VATAmount = 0m,
                LineTotal = 0m,
                CostOfGoodsSold = 0m,
                GrossProfit = 0m,
                CreatedAt = now
            });
        }

        sale.SubTotal = RoundMoney(
            sale.SaleItems.Sum(x => x.UnitSellingPrice * x.Quantity));

        if (sale.DiscountAmount > sale.SubTotal)
        {
            throw new ArgumentException(
                "Invoice discount cannot exceed the subtotal.");
        }

        var eligibleSubtotal = sale.SubTotal;
        var remainingDiscount = sale.DiscountAmount;

        for (var i = 0; i < sale.SaleItems.Count; i++)
        {
            var item = sale.SaleItems.ElementAt(i);
            var itemSubtotal = RoundMoney(
                item.UnitSellingPrice * item.Quantity);

            var allocatedDiscount = i == sale.SaleItems.Count - 1
                ? remainingDiscount
                : eligibleSubtotal <= 0m
                    ? 0m
                    : RoundMoney(
                        sale.DiscountAmount * itemSubtotal / eligibleSubtotal);

            allocatedDiscount = Math.Clamp(
                allocatedDiscount, 0m, Math.Max(0m, remainingDiscount));

            remainingDiscount = RoundMoney(
                remainingDiscount - allocatedDiscount);

            item.DiscountAmount = allocatedDiscount;

            var taxableAmount = RoundMoney(
                itemSubtotal - allocatedDiscount);

            item.VATAmount = RoundMoney(
                taxableAmount * item.VATRate / 100m);

            item.LineTotal = RoundMoney(
                taxableAmount + item.VATAmount);
        }

        sale.VATAmount = RoundMoney(
            sale.SaleItems.Sum(x => x.VATAmount));

        sale.GrandTotal = RoundMoney(
            sale.SubTotal
            - sale.DiscountAmount
            + sale.LabourCharge
            + sale.VATAmount);

        if (sale.GrandTotal < 0m)
            throw new ArgumentException("Sale total cannot be negative.");

        var created = await _repository.CreateAndCompleteAsync(
            sale, cancellationToken);

        if (created is null)
        {
            throw new InvalidOperationException(
                "The sale could not be created.");
        }

        return Map(created);
    }

    public async Task<SaleResponse?> AddPaymentAsync(
        Guid id,
        SalePaymentCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (id == Guid.Empty)
            throw new ArgumentException("Sale ID cannot be empty.");

        var roundedPaymentAmount = RoundMoney(request.Amount);

        if (roundedPaymentAmount <= 0m)
        {
            throw new ArgumentException(
                "Payment amount must be at least 0.001 OMR.");
        }

        var method = request.PaymentMethod?.Trim();

        if (string.IsNullOrWhiteSpace(method) || method.Length > 50)
            throw new ArgumentException("Provide a valid payment method.");

        if (request.PaymentReference?.Length > 150)
            throw new ArgumentException("Payment reference is too long.");

        if (request.Notes?.Length > 1000)
            throw new ArgumentException("Payment notes are too long.");

        var payment = new SalePayment
        {
            SalePaymentId = Guid.NewGuid(),
            SaleId = id,
            PaymentMethod = method,
            Amount = roundedPaymentAmount,
            PaymentReference = string.IsNullOrWhiteSpace(request.PaymentReference)
                ? null
                : request.PaymentReference.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes)
                ? null
                : request.Notes.Trim(),
            PaidAt = DateTime.Now,
            CreatedAt = DateTime.Now
        };

        var sale = await _repository.AddPaymentAsync(
            id, payment, cancellationToken);

        return sale is null ? null : Map(sale);
    }

    public async Task<SaleResponse?> UpdateAsync(
    Guid id,
    SaleUpdateRequest request,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (id == Guid.Empty)
            throw new ArgumentException("Sale ID cannot be empty.");

        if (request.DiscountAmount < 0m)
            throw new ArgumentException("Discount cannot be negative.");

        if (request.LabourCharge < 0m)
            throw new ArgumentException("Labour charge cannot be negative.");

        if (request.Notes?.Length > 1000)
            throw new ArgumentException("Notes cannot exceed 1000 characters.");

        if (request.CustomerId.HasValue)
        {
            if (request.CustomerId.Value == Guid.Empty ||
                !await _repository.CustomerExistsAsync(
                    request.CustomerId.Value,
                    cancellationToken))
            {
                throw new ArgumentException(
                    "The selected customer was not found or is inactive.");
            }
        }

        var updated = await _repository.UpdateAsync(
            id,
            request.CustomerId,
            RoundMoney(request.DiscountAmount),
            RoundMoney(request.LabourCharge),
            string.IsNullOrWhiteSpace(request.Notes)
                ? null
                : request.Notes.Trim(),
            cancellationToken);

        return updated is null ? null : Map(updated);
    }

    public Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Sale ID cannot be empty.");

        return _repository.SetDeletedAsync(
            id,
            true,
            cancellationToken);
    }

    public async Task<SaleResponse?> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Sale ID cannot be empty.");

        var restored = await _repository.SetDeletedAsync(
            id,
            false,
            cancellationToken);

        if (!restored)
            return null;

        var sale = await _repository.GetByIdAsync(
            id,
            cancellationToken);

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
            CustomerName = sale.Customer?.CustomerName,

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

            Items = sale.SaleItems
                .Select(item => new SaleItemResponse
                {
                    SaleItemId = item.SaleItemId,

                    ProductId = item.ProductId,

                    ProductCode =
                        item.Product?.ProductCode ?? string.Empty,

                    ProductName =
                        item.Product?.ProductName ?? string.Empty,

                    Unit =
                        item.Product?.Unit ?? string.Empty,

                    Quantity = item.Quantity,

                    UnitSellingPrice = item.UnitSellingPrice,

                    DiscountAmount = item.DiscountAmount,

                    VATRate = item.VATRate,

                    VATAmount = item.VATAmount,

                    LineTotal = item.LineTotal,

                    CostOfGoodsSold = item.CostOfGoodsSold,

                    GrossProfit = item.GrossProfit,

                    CostAllocations = item.CostAllocations

                        .OrderBy(x => x.InventoryLot?.ReceivedDate)

                        .ThenBy(x => x.InventoryLotId)

                        .ThenBy(x => x.SaleItemCostAllocationId)

                        .Select(x =>
                            new SaleItemCostAllocationResponse
                            {
                                SaleItemCostAllocationId =
                                    x.SaleItemCostAllocationId,

                                InventoryLotId =
                                    x.InventoryLotId,

                                QuantityAllocated =
                                    x.QuantityAllocated,

                                UnitCost =
                                    x.UnitCost,

                                TotalCost =
                                    x.TotalCost
                            })

                        .ToList()
                })
                .ToList()
        };
    }
}
