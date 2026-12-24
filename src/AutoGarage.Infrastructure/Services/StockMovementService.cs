
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Features.StockMovements;

public sealed class StockMovementService : IStockMovementService
{
    private readonly IStockMovementRepository _repository;

    public StockMovementService(IStockMovementRepository repository)
    {
        _repository = repository;
    }

    public async Task<StockMovementPagedResponse> GetAllAsync(
        string? search,
        Guid? productId,
        string? movementType,
        string? referenceType,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (productId == Guid.Empty)
            throw new ArgumentException("Product ID cannot be empty.");

        if (fromDate.HasValue && toDate.HasValue &&
            fromDate.Value.Date > toDate.Value.Date)
        {
            throw new ArgumentException(
                "From date cannot be later than To date.");
        }

        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _repository.GetAllAsync(
            search,
            productId,
            NormalizeFilter(movementType),
            NormalizeFilter(referenceType),
            fromDate,
            toDate,
            page,
            pageSize,
            cancellationToken);

        return new StockMovementPagedResponse
        {
            Items = result.Items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task<StockMovementResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException(
                "Stock movement ID cannot be empty.");

        var movement = await _repository.GetByIdAsync(
            id, cancellationToken);

        return movement is null ? null : Map(movement);
    }

    private static string? NormalizeFilter(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static StockMovementResponse Map(StockMovement movement)
    {
        return new StockMovementResponse
        {
            StockMovementId = movement.StockMovementId,
            ProductId = movement.ProductId,
            ProductCode = movement.Product?.ProductCode ?? string.Empty,
            ProductName = movement.Product?.ProductName ?? string.Empty,
            InventoryLotId = movement.InventoryLotId,
            LotNumber = movement.InventoryLot?.LotNumber ?? string.Empty,
            MovementType = movement.MovementType,
            QuantityIn = movement.QuantityIn,
            QuantityOut = movement.QuantityOut,
            UnitCost = movement.UnitCost,
            ReferenceType = movement.ReferenceType,
            ReferenceId = movement.ReferenceId,
            MovementDate = movement.MovementDate,
            Notes = movement.Notes,
            CreatedAt = movement.CreatedAt
        };
    }
}
