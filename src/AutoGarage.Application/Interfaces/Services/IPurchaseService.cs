using AutoGarage.Application.Features.Purchases;

namespace AutoGarage.Application.Interfaces.Services;

public interface IPurchaseService
{
    Task<PurchasePagedResponse> GetAllAsync(
        string? search,
        Guid? supplierId,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PurchaseResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PurchaseResponse> CreateAsync(
        PurchaseCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<PurchaseResponse?> UpdateAsync(
        Guid id,
        PurchaseUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PurchaseResponse?> AddPaymentAsync(
        Guid purchaseId,
        PurchasePaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PurchasePaymentResponse>?> GetPaymentsAsync(
        Guid purchaseId,
        CancellationToken cancellationToken = default);
}