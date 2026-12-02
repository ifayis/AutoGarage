
using AutoGarage.Application.Features.ProductLocations;
using AutoGarage.Application.Features.Products;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class ProductService : IProductService
{
    private readonly IProductRepository _repository;

    public ProductService(IProductRepository repository)
    {
        _repository = repository;
    }

    public async Task<ProductPagedResponse> GetAllAsync(
        string? search,
        Guid? categoryId,
        int page,
        int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var (items, total) = await _repository.GetAllAsync(
            search,
            categoryId,
            page,
            pageSize,
            includeDeleted,
            cancellationToken);

        return new ProductPagedResponse
        {
            Items = items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<ProductResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var product = await _repository.GetByIdAsync(
            id,
            cancellationToken);

        return product is null || product.IsDeleted
            ? null
            : Map(product);
    }

    public Task<ProductResponse> CreateAsync(
        ProductRequest request,
        long? userId,
        CancellationToken cancellationToken = default)
    {
        return _repository.ExecuteInTransactionAsync(
            async () =>
            {
                var code = request.ProductCode.Trim();

                if (await _repository.ProductCodeExistsAsync(
                        code, null, cancellationToken))
                {
                    throw new InvalidOperationException(
                        "A product with this code already exists.");
                }

                if (!await _repository.CategoryExistsAsync(
                        request.CategoryId,
                        cancellationToken))
                {
                    throw new InvalidOperationException(
                        "The selected category does not exist " +
                        "or is inactive.");
                }

                var barcodes = NormalizeBarcodes(
                    request.Barcodes);

                foreach (var barcode in barcodes)
                {
                    if (await _repository.BarcodeExistsAsync(
                            barcode, null, cancellationToken))
                    {
                        throw new InvalidOperationException(
                            $"Barcode '{barcode}' is already " +
                            "assigned to another product.");
                    }
                }

                var locations = NormalizeLocations(
                    request.Locations);

                if (!request.IsActive &&
                    locations is { Count: > 0 })
                {
                    throw new InvalidOperationException(
                        "Storage locations cannot be assigned " +
                        "to an inactive product.");
                }

                if (locations != null)
                {
                    await _repository.ValidateLocationsAsync(
                        locations
                            .Select(x => x.StoreRoomLocationId)
                            .ToArray(),
                        cancellationToken);
                }

                var now = DateTime.UtcNow;

                var product = new Product
                {
                    ProductId = Guid.NewGuid(),
                    ProductCode = code,

                    ProductName =
                        request.ProductName.Trim(),

                    CategoryId = request.CategoryId,
                    Brand = Clean(request.Brand),
                    Unit = request.Unit.Trim(),
                    SellingPrice = request.SellingPrice,
                    VATApplicable = request.VATApplicable,
                    RestockLevel = request.RestockLevel,
                    MinimumStock = request.MinimumStock,
                    IsActive = request.IsActive,
                    CreatedAt = now,
                    CreatedBy = userId,

                    ProductBarcodes = barcodes
                        .Select((value, index) =>
                            new ProductBarcode
                            {
                                Barcode = value,
                                IsPrimary = index == 0,
                                CreatedAt = now
                            })
                        .ToList()
                };

                await _repository.AddAsync(
                    product,
                    cancellationToken);

                await _repository.SaveChangesAsync(
                    cancellationToken);

                if (locations is { Count: > 0 })
                {
                    await _repository.SynchronizeLocationsAsync(
                        product,
                        locations,
                        cancellationToken);
                }

                var saved = await _repository.GetByIdAsync(
                    product.ProductId,
                    cancellationToken);

                return Map(saved ?? product);
            },
            cancellationToken);
    }

    public Task<ProductResponse?> UpdateAsync(
        Guid id,
        ProductRequest request,
        long? userId,
        CancellationToken cancellationToken = default)
    {
        return _repository.ExecuteInTransactionAsync<ProductResponse?>(
            async () =>
            {
                var product = await _repository.GetByIdAsync(
                    id,
                    cancellationToken);

                if (product is null || product.IsDeleted)
                    return null;

                var code = request.ProductCode.Trim();

                if (await _repository.ProductCodeExistsAsync(
                        code, id, cancellationToken))
                {
                    throw new InvalidOperationException(
                        "A product with this code already exists.");
                }

                if (!await _repository.CategoryExistsAsync(
                        request.CategoryId,
                        cancellationToken))
                {
                    throw new InvalidOperationException(
                        "The selected category does not exist " +
                        "or is inactive.");
                }

                var requestedBarcodes = NormalizeBarcodes(
                    request.Barcodes);

                foreach (var barcode in requestedBarcodes)
                {
                    if (await _repository.BarcodeExistsAsync(
                            barcode, id, cancellationToken))
                    {
                        throw new InvalidOperationException(
                            $"Barcode '{barcode}' is already " +
                            "assigned to another product.");
                    }
                }

                var locations = NormalizeLocations(
                    request.Locations);

                if (!request.IsActive &&
                    locations is { Count: > 0 })
                {
                    throw new InvalidOperationException(
                        "Storage locations cannot be assigned " +
                        "to an inactive product.");
                }

                if (locations != null)
                {
                    await _repository.ValidateLocationsAsync(
                        locations
                            .Select(x => x.StoreRoomLocationId)
                            .ToArray(),
                        cancellationToken);
                }
                else if (request.IsActive)
                {
                    // Validate retained locations when
                    // updating or reactivating a product.
                    await _repository.ValidateLocationsAsync(
                        product.ProductLocations
                            .Select(x => x.StoreRoomLocationId)
                            .ToArray(),
                        cancellationToken);
                }

                var now = DateTime.UtcNow;

                product.ProductCode = code;
                product.ProductName = request.ProductName.Trim();
                product.CategoryId = request.CategoryId;
                product.Brand = Clean(request.Brand);
                product.Unit = request.Unit.Trim();
                product.SellingPrice = request.SellingPrice;
                product.VATApplicable = request.VATApplicable;
                product.RestockLevel = request.RestockLevel;
                product.MinimumStock = request.MinimumStock;
                product.IsActive = request.IsActive;
                product.UpdatedAt = now;
                product.UpdatedBy = userId;

                // Remove obsolete barcodes.
                var existingBarcodes =
                    product.ProductBarcodes.ToList();

                foreach (var existing in existingBarcodes)
                {
                    var stillRequested =
                        requestedBarcodes.Any(value =>
                            string.Equals(
                                value,
                                existing.Barcode,
                                StringComparison.OrdinalIgnoreCase));

                    if (!stillRequested)
                    {
                        product.ProductBarcodes.Remove(existing);

                        await _repository.RemoveBarcodeAsync(
                            existing,
                            cancellationToken);
                    }
                }

                // Add or update requested barcodes.
                foreach (var (barcode, index)
                         in requestedBarcodes.Select(
                             (value, index) => (value, index)))
                {
                    var existing =
                        product.ProductBarcodes.FirstOrDefault(b =>
                            string.Equals(
                                b.Barcode,
                                barcode,
                                StringComparison.OrdinalIgnoreCase));

                    if (existing is null)
                    {
                        product.ProductBarcodes.Add(
                            new ProductBarcode
                            {
                                ProductId = product.ProductId,
                                Barcode = barcode,
                                IsPrimary = index == 0,
                                CreatedAt = now
                            });
                    }
                    else
                    {
                        existing.IsPrimary = index == 0;
                    }
                }

                // Null means preserve existing assignments.
                // An empty list means remove all assignments.
                if (locations != null)
                {
                    await _repository.SynchronizeLocationsAsync(
                        product,
                        locations,
                        cancellationToken);
                }

                await _repository.SaveChangesAsync(
                    cancellationToken);

                var updated = await _repository.GetByIdAsync(
                    id,
                    cancellationToken);

                return Map(updated ?? product);
            },
            cancellationToken);
    }

    public Task<bool> DeleteAsync(
        Guid id,
        long? userId,
        CancellationToken cancellationToken = default)
    {
        return _repository.ExecuteInTransactionAsync(
            async () =>
            {
                var product = await _repository.GetByIdAsync(
                    id,
                    cancellationToken);

                if (product is null || product.IsDeleted)
                    return false;

                var now = DateTime.UtcNow;

                product.IsDeleted = true;
                product.IsActive = false;
                product.DeletedAt = now;
                product.DeletedBy = userId;
                product.UpdatedAt = now;
                product.UpdatedBy = userId;

                // Preserve storage assignments for restoration.

                await _repository.SaveChangesAsync(
                    cancellationToken);

                return true;
            },
            cancellationToken);
    }

    public Task<bool> RestoreAsync(
        Guid id,
        long? userId,
        CancellationToken cancellationToken = default)
    {
        return _repository.ExecuteInTransactionAsync(
            async () =>
            {
                var product = await _repository.GetByIdAsync(
                    id,
                    cancellationToken);

                if (product is null || !product.IsDeleted)
                    return false;

                if (await _repository.ProductCodeExistsAsync(
                        product.ProductCode,
                        id,
                        cancellationToken))
                {
                    throw new InvalidOperationException(
                        "Another product already uses " +
                        "this product code.");
                }

                if (!await _repository.CategoryExistsAsync(
                        product.CategoryId,
                        cancellationToken))
                {
                    throw new InvalidOperationException(
                        "Restore the associated category first, " +
                        "or assign an active category.");
                }

                foreach (var barcode in product.ProductBarcodes)
                {
                    if (await _repository.BarcodeExistsAsync(
                            barcode.Barcode,
                            id,
                            cancellationToken))
                    {
                        throw new InvalidOperationException(
                            $"Barcode '{barcode.Barcode}' is " +
                            "already assigned to another product.");
                    }
                }

                await _repository.ValidateLocationsAsync(
                    product.ProductLocations
                        .Select(x => x.StoreRoomLocationId)
                        .ToArray(),
                    cancellationToken);

                var now = DateTime.UtcNow;

                product.IsDeleted = false;
                product.IsActive = true;
                product.DeletedAt = null;
                product.DeletedBy = null;
                product.UpdatedAt = now;
                product.UpdatedBy = userId;

                await _repository.SaveChangesAsync(
                    cancellationToken);

                return true;
            },
            cancellationToken);
    }

    private static List<ProductLocationRequest>? NormalizeLocations(
        IEnumerable<ProductLocationRequest>? values)
    {
        if (values is null)
            return null;

        var locations = values.ToList();

        if (locations.Any(x => x is null))
        {
            throw new InvalidOperationException(
                "Storage location entries cannot be null.");
        }

        if (locations.Any(x =>
                x.StoreRoomLocationId == Guid.Empty))
        {
            throw new InvalidOperationException(
                "A valid storage location ID is required.");
        }

        if (locations
                .Select(x => x.StoreRoomLocationId)
                .Distinct()
                .Count() != locations.Count)
        {
            throw new InvalidOperationException(
                "Duplicate storage locations are not allowed.");
        }

        if (locations.Count(x => x.IsPrimary) > 1)
        {
            throw new InvalidOperationException(
                "Only one primary storage location is allowed.");
        }

        var primaryId = locations
            .FirstOrDefault(x => x.IsPrimary)
            ?.StoreRoomLocationId;

        if (!primaryId.HasValue && locations.Count > 0)
        {
            primaryId = locations[0].StoreRoomLocationId;
        }

        return locations.Select(x =>
            new ProductLocationRequest
            {
                StoreRoomLocationId = x.StoreRoomLocationId,

                IsPrimary =
                    x.StoreRoomLocationId == primaryId
            })
            .ToList();
    }

    private static List<string> NormalizeBarcodes(
        IEnumerable<string>? values)
    {
        var barcodes = (values ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (barcodes.Any(x => x.Length > 150))
        {
            throw new InvalidOperationException(
                "A barcode cannot exceed 150 characters.");
        }

        return barcodes;
    }

    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    private static ProductResponse Map(Product x) => new()
    {
        ProductId = x.ProductId,
        ProductCode = x.ProductCode,
        ProductName = x.ProductName,
        CategoryId = x.CategoryId,
        CategoryName = x.Category?.CategoryName,
        Brand = x.Brand,
        Unit = x.Unit,
        SellingPrice = x.SellingPrice,
        VATApplicable = x.VATApplicable,
        RestockLevel = x.RestockLevel,
        MinimumStock = x.MinimumStock,

        AvailableStock = x.StockBalances
            .Sum(s => s.QuantityOnHand),

        IsActive = x.IsActive,
        IsDeleted = x.IsDeleted,
        CreatedAt = x.CreatedAt,

        Barcodes = x.ProductBarcodes
            .OrderByDescending(b => b.IsPrimary)
            .Select(b => b.Barcode)
            .ToList(),

        Locations = x.ProductLocations
            .Where(p => p.StoreRoomLocation != null)
            .OrderByDescending(p => p.IsPrimary)
            .ThenBy(p => p.StoreRoomLocation!.StoreRoom!.RoomName)
            .ThenBy(p => p.StoreRoomLocation!.LocationCode)
            .Select(p => new ProductLocationResponse
            {
                ProductLocationId = p.ProductLocationId,
                ProductId = x.ProductId,
                ProductCode = x.ProductCode,
                ProductName = x.ProductName,

                StoreRoomId =
                    p.StoreRoomLocation!.StoreRoomId,

                RoomName =
                    p.StoreRoomLocation.StoreRoom?.RoomName
                    ?? string.Empty,

                StoreRoomLocationId =
                    p.StoreRoomLocationId,

                LocationCode =
                    p.StoreRoomLocation.LocationCode,

                RackNumber =
                    p.StoreRoomLocation.RackNumber,

                ShelfNumber =
                    p.StoreRoomLocation.ShelfNumber,

                BinNumber =
                    p.StoreRoomLocation.BinNumber,

                LocationNotes =
                    p.StoreRoomLocation.LocationNotes,

                IsPrimary = p.IsPrimary,
                CreatedAt = p.CreatedAt
            })
            .ToList()
    };
}
