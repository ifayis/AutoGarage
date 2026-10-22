
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IStockMovementRepository
{
    Task<(IReadOnlyList<StockMovement> Items, int TotalCount)> GetAllAsync(
        string? search,
        Guid? productId,
        string? movementType,
        string? referenceType,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<StockMovement?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
