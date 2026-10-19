using AutoGarage.Application.Features.Suppliers;

namespace AutoGarage.Application.Interfaces.Services;

public interface ISupplierService
{
    Task<SupplierPagedResponse> GetAllAsync(string? search, int page, int pageSize,
        bool includeDeleted = false, CancellationToken cancellationToken = default);
    Task<SupplierResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SupplierResponse> CreateAsync(SupplierRequest request, long? userId,
        CancellationToken cancellationToken = default);
    Task<SupplierResponse?> UpdateAsync(Guid id, SupplierRequest request, long? userId,
        CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid id, long? userId, CancellationToken cancellationToken = default);
    Task<bool> RestoreAsync(Guid id, long? userId, CancellationToken cancellationToken = default);
}
