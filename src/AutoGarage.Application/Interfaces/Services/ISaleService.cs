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

    Task<SaleResponse> CreateAsync(
        SaleCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<SaleResponse?> AddPaymentAsync(
        Guid id,
        SalePaymentCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<SaleResponse?> UpdateAsync(
        Guid id,
        SaleUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<SaleResponse?> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}