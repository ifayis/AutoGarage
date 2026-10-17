
using AutoGarage.Application.Features.Products;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _repository;

    public ProductService(IProductRepository repository)
    {
        _repository = repository;
    }

    public async Task<ProductPagedResponse> GetAllAsync(
        string? search, long? categoryId, int page, int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        if (page < 1)
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be at least 1.");

        if (pageSize < 1 || pageSize > 100)
            throw new ArgumentOutOfRangeException(nameof(pageSize),
                "Page size must be between 1 and 100.");

        if (categoryId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(categoryId));

        var items = await _repository.GetAllAsync(
            search, categoryId, page, pageSize, includeDeleted, cancellationToken);

        var totalCount = await _repository.CountAsync(
            search, categoryId, includeDeleted, cancellationToken);

        return new ProductPagedResponse
        {
            Items = items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<ProductResponse?> GetByIdAsync(
        long productId, CancellationToken cancellationToken = default)
    {
        if (productId <= 0)
            throw new ArgumentOutOfRangeException(nameof(productId));

        var product = await _repository.GetByIdAsync(productId, cancellationToken);
        return product is null ? null : Map(product);
    }

    public async Task<long> CreateAsync(
        ProductRequest request, long? userId,
        CancellationToken cancellationToken = default)
    {
        Validate(request);

        request.ProductCode = request.ProductCode.Trim();

        if (await _repository.ProductCodeExistsAsync(
            request.ProductCode, cancellationToken: cancellationToken))
            throw new InvalidOperationException("This product code already exists.");

        if (!await _repository.CategoryExistsAsync(
            request.CategoryId, cancellationToken))
            throw new InvalidOperationException(
                "The selected category does not exist, is deleted, or is inactive.");

        var product = new Product
        {
            ProductCode = request.ProductCode,
            ProductName = request.ProductName.Trim(),
            PartName = Clean(request.PartName),
            CategoryId = request.CategoryId,
            Brand = Clean(request.Brand),
            Description = Clean(request.Description),
            Unit = request.Unit.Trim(),
            PurchasePrice = request.PurchasePrice,
            SellingPrice = request.SellingPrice,
            VATApplicable = request.VATApplicable,
            RestockLevel = request.RestockLevel,
            MinimumStock = request.MinimumStock,
            IsActive = request.IsActive,
            CreatedBy = userId,
            Barcodes = NormalizeBarcodes(request.Barcodes)
        };

        return await _repository.CreateAsync(product, cancellationToken);
    }

    public async Task<bool> UpdateAsync(
        long productId, ProductRequest request, long? userId,
        CancellationToken cancellationToken = default)
    {
        if (productId <= 0)
            throw new ArgumentOutOfRangeException(nameof(productId));

        Validate(request);
        request.ProductCode = request.ProductCode.Trim();

        if (await _repository.ProductCodeExistsAsync(
            request.ProductCode, productId, cancellationToken))
            throw new InvalidOperationException("This product code already exists.");

        if (!await _repository.CategoryExistsAsync(
            request.CategoryId, cancellationToken))
            throw new InvalidOperationException(
                "The selected category does not exist, is deleted, or is inactive.");

        var product = new Product
        {
            ProductId = productId,
            ProductCode = request.ProductCode,
            ProductName = request.ProductName.Trim(),
            PartName = Clean(request.PartName),
            CategoryId = request.CategoryId,
            Brand = Clean(request.Brand),
            Description = Clean(request.Description),
            Unit = request.Unit.Trim(),
            PurchasePrice = request.PurchasePrice,
            SellingPrice = request.SellingPrice,
            VATApplicable = request.VATApplicable,
            RestockLevel = request.RestockLevel,
            MinimumStock = request.MinimumStock,
            IsActive = request.IsActive,
            UpdatedBy = userId,
            Barcodes = NormalizeBarcodes(request.Barcodes)
        };

        return await _repository.UpdateAsync(product, cancellationToken);
    }

    public Task<bool> SoftDeleteAsync(
        long productId, long? userId,
        CancellationToken cancellationToken = default)
    {
        if (productId <= 0)
            throw new ArgumentOutOfRangeException(nameof(productId));

        return _repository.SoftDeleteAsync(productId, userId, cancellationToken);
    }

    public Task<bool> RestoreAsync(
        long productId, CancellationToken cancellationToken = default)
    {
        if (productId <= 0)
            throw new ArgumentOutOfRangeException(nameof(productId));

        return _repository.RestoreAsync(productId, cancellationToken);
    }

    private static void Validate(ProductRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ProductCode))
            throw new ArgumentException("Product code is required.");

        if (string.IsNullOrWhiteSpace(request.ProductName))
            throw new ArgumentException("Product name is required.");

        if (string.IsNullOrWhiteSpace(request.Unit))
            throw new ArgumentException("Unit is required.");

        if (request.PurchasePrice < 0 || request.SellingPrice < 0 ||
            request.RestockLevel < 0 || request.MinimumStock < 0)
            throw new ArgumentException("Prices and stock levels cannot be negative.");

        if (request.Barcodes is null)
            throw new ArgumentException("Barcodes cannot be null.");

        if (request.Barcodes.Any(b => b?.Trim().Length > 100))
            throw new ArgumentException("Each barcode must be 100 characters or fewer.");

        var normalized = NormalizeBarcodes(request.Barcodes);
        if (normalized.Count != request.Barcodes
                .Count(b => !string.IsNullOrWhiteSpace(b)))
            throw new ArgumentException("Duplicate barcodes are not allowed.");
    }

    private static List<string> NormalizeBarcodes(List<string> barcodes) =>
        barcodes
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ProductResponse Map(Product p) => new()
    {
        ProductId = p.ProductId,
        ProductCode = p.ProductCode,
        ProductName = p.ProductName,
        PartName = p.PartName,
        CategoryId = p.CategoryId,
        CategoryName = p.CategoryName,
        Brand = p.Brand,
        Description = p.Description,
        Unit = p.Unit,
        PurchasePrice = p.PurchasePrice,
        SellingPrice = p.SellingPrice,
        VATApplicable = p.VATApplicable,
        RestockLevel = p.RestockLevel,
        MinimumStock = p.MinimumStock,
        IsActive = p.IsActive,
        IsDeleted = p.IsDeleted,
        CreatedAt = p.CreatedAt,
        UpdatedAt = p.UpdatedAt,
        Barcodes = p.Barcodes
    };
}
