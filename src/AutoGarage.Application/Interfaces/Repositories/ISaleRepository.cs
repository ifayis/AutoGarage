using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface ISaleRepository
{
    Task<(IReadOnlyList<Sale> Items, int TotalCount)> GetAllAsync(
        string? search,
        DateTime? fromDate,
        DateTime? toDate,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Sale?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, Product>> GetActiveProductsByIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<bool> CustomerExistsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<Sale?> CreateAndCompleteAsync(
        Sale sale,
        CancellationToken cancellationToken = default);

    Task<Sale?> AddPaymentAsync(
        Guid saleId,
        SalePayment payment,
        CancellationToken cancellationToken = default);

    Task<Sale?> UpdateAsync(
        Guid id,
        Guid? customerId,
        decimal discountAmount,
        decimal labourCharge,
        string? notes,
        CancellationToken cancellationToken = default);

    Task<bool> SetDeletedAsync(
        Guid id,
        bool isDeleted,
        CancellationToken cancellationToken = default);
}