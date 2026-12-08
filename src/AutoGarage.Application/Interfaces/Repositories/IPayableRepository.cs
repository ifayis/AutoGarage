using AutoGarage.Application.Features.Payables;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IPayableRepository
{
    Task<PayableSummaryResponse> GetSummaryAsync(
        CancellationToken cancellationToken = default);

    Task<PayablePagedResponse<SupplierPayableResponse>>
        GetAllAsync(
            string? search,
            bool outstandingOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);

    Task<SupplierPayableResponse?> GetBySupplierIdAsync(
        Guid supplierId,
        CancellationToken cancellationToken = default);

    Task<PayablePagedResponse<PayablePurchaseResponse>?>
        GetPurchasesAsync(
            Guid supplierId,
            string? paymentStatus,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);
}