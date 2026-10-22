
using AutoGarage.Application.Features.StockMovements;

namespace AutoGarage.Application.Interfaces.Services;

public interface IStockMovementService
{
    Task<StockMovementPagedResponse> GetAllAsync(
        string? search,
        Guid? productId,
        string? movementType,
        string? referenceType,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<StockMovementResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
