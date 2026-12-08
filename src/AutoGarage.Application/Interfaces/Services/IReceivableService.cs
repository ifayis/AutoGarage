using AutoGarage.Application.Features.Receivables;

namespace AutoGarage.Application.Interfaces.Services;

public interface IReceivableService
{
    Task<ReceivableSummaryResponse> GetSummaryAsync(
        CancellationToken cancellationToken = default);

    Task<ReceivablePagedResponse<CustomerReceivableResponse>>
        GetAllAsync(
            string? search,
            bool outstandingOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);

    Task<CustomerReceivableResponse?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<ReceivablePagedResponse<ReceivableInvoiceResponse>?>
        GetInvoicesAsync(
            Guid customerId,
            string? paymentStatus,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);

    Task<ReceivablePagedResponse<ReceivableInvoiceResponse>>
        GetUnassignedInvoicesAsync(
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);
}