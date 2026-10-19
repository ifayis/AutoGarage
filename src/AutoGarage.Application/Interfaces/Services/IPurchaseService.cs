using AutoGarage.Application.Features.Purchases;

namespace AutoGarage.Application.Interfaces.Services;

public interface IPurchaseService
{
    Task<PurchasePagedResponse> GetAllAsync(string? search, Guid? supplierId,
        DateTime? fromDate, DateTime? toDate, int page, int pageSize,
        CancellationToken cancellationToken = default);
    Task<PurchaseResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> CreateDraftAsync(PurchaseCreateRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseResponse?> ReceiveAsync(Guid id, CancellationToken cancellationToken = default);
}
