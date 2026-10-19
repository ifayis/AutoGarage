using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IPurchaseRepository
{
    Task<(IReadOnlyList<Purchase> Items, int TotalCount)> GetAllAsync(
        string? search,
        Guid? supplierId,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Purchase?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Supplier?> GetActiveSupplierAsync(Guid supplierId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, Product>> GetActiveProductsByIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task AddAsync(Purchase purchase, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Receives a draft purchase and atomically creates FIFO lots, stock movements,
    /// updates stock balances, and changes the purchase status to Received.
    /// </summary>
    Task<Purchase?> ReceiveAsync(Guid purchaseId, CancellationToken cancellationToken = default);
}
