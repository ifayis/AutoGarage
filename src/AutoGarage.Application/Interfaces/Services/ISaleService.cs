
using AutoGarage.Application.Features.Sales;

namespace AutoGarage.Application.Interfaces.Services;

public interface ISaleService
{
    Task<SalePagedResponse> GetAllAsync(
        string? search,
        DateTime? fromDate,
        DateTime? toDate,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<SaleResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<SaleResponse> CreateDraftAsync(
        SaleCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<SaleResponse?> CompleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<SaleResponse?> AddPaymentAsync(
        Guid id,
        SalePaymentCreateRequest request,
        CancellationToken cancellationToken = default);
}
