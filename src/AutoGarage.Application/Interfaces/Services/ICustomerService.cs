
using AutoGarage.Application.Features.Customers;

namespace AutoGarage.Application.Interfaces.Services;

public interface ICustomerService
{
    Task<CustomerPagedResponse> GetAllAsync(
        string? search,
        bool includeDeleted,
        bool? isActive,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CustomerResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<CustomerResponse> CreateAsync(
        CustomerCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<CustomerResponse?> UpdateAsync(
        Guid id,
        CustomerUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
