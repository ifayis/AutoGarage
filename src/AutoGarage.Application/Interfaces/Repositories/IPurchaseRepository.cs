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

    Task<Purchase?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<Supplier?> GetActiveSupplierAsync(
        Guid supplierId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, Product>> GetActiveProductsByIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<Purchase?> CreateAndReceiveAsync(
        Purchase purchase,
        CancellationToken cancellationToken = default);

    Task<Purchase?> UpdateAsync(
        Guid id,
        Purchase updatedPurchase,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<Purchase?> AddPaymentAsync(
        Guid purchaseId,
        PurchasePayment payment,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PurchasePayment>?> GetPaymentsAsync(
        Guid purchaseId,
        CancellationToken cancellationToken = default);
}