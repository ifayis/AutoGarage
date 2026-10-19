using AutoGarage.Application.Features.Suppliers;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class SupplierService : ISupplierService
{
    private readonly ISupplierRepository _repository;
    public SupplierService(ISupplierRepository repository) => _repository = repository;

    public async Task<SupplierPagedResponse> GetAllAsync(string? search, int page, int pageSize,
        bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var (items, total) = await _repository.GetAllAsync(search, page, pageSize, includeDeleted, cancellationToken);
        return new SupplierPagedResponse { Items = items.Select(Map).ToList(), Page = page, PageSize = pageSize, TotalCount = total };
    }

    public async Task<SupplierResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var supplier = await _repository.GetByIdAsync(id, cancellationToken);
        return supplier is null || supplier.IsDeleted ? null : Map(supplier);
    }

    public async Task<SupplierResponse> CreateAsync(SupplierRequest request, long? userId, CancellationToken cancellationToken = default)
    {
        var companyName = request.CompanyName.Trim();
        if (await _repository.ExistsByCompanyNameAsync(companyName, null, cancellationToken))
            throw new InvalidOperationException("A supplier with this company name already exists.");

        var now = DateTime.UtcNow;
        var supplier = new Supplier
        {
            SupplierId = Guid.NewGuid(), CompanyName = companyName,
            ContactPerson = Clean(request.ContactPerson), Mobile = Clean(request.Mobile),
            Email = Clean(request.Email)?.ToLowerInvariant(), Address = Clean(request.Address),
            VATIN = Clean(request.VATIN), CRNumber = Clean(request.CRNumber), Notes = Clean(request.Notes),
            IsActive = request.IsActive, CreatedAt = now, CreatedBy = userId
        };
        await _repository.AddAsync(supplier, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return Map(supplier);
    }

    public async Task<SupplierResponse?> UpdateAsync(Guid id, SupplierRequest request, long? userId, CancellationToken cancellationToken = default)
    {
        var supplier = await _repository.GetByIdAsync(id, cancellationToken);
        if (supplier is null || supplier.IsDeleted) return null;
        var companyName = request.CompanyName.Trim();
        if (await _repository.ExistsByCompanyNameAsync(companyName, id, cancellationToken))
            throw new InvalidOperationException("A supplier with this company name already exists.");

        supplier.CompanyName = companyName;
        supplier.ContactPerson = Clean(request.ContactPerson); supplier.Mobile = Clean(request.Mobile);
        supplier.Email = Clean(request.Email)?.ToLowerInvariant(); supplier.Address = Clean(request.Address);
        supplier.VATIN = Clean(request.VATIN); supplier.CRNumber = Clean(request.CRNumber);
        supplier.Notes = Clean(request.Notes); supplier.IsActive = request.IsActive;
        supplier.UpdatedAt = DateTime.UtcNow; supplier.UpdatedBy = userId;
        await _repository.SaveChangesAsync(cancellationToken);
        return Map(supplier);
    }

    public async Task<bool> DeleteAsync(Guid id, long? userId, CancellationToken cancellationToken = default)
    {
        var supplier = await _repository.GetByIdAsync(id, cancellationToken);
        if (supplier is null || supplier.IsDeleted) return false;
        if (await _repository.HasPurchasesAsync(id, cancellationToken))
            throw new InvalidOperationException("This supplier has purchase records and cannot be deleted. Deactivate it instead.");
        supplier.IsDeleted = true; supplier.IsActive = false; supplier.DeletedAt = DateTime.UtcNow;
        supplier.DeletedBy = userId; supplier.UpdatedAt = DateTime.UtcNow; supplier.UpdatedBy = userId;
        await _repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RestoreAsync(Guid id, long? userId, CancellationToken cancellationToken = default)
    {
        var supplier = await _repository.GetByIdAsync(id, cancellationToken);
        if (supplier is null || !supplier.IsDeleted) return false;
        if (await _repository.ExistsByCompanyNameAsync(supplier.CompanyName, id, cancellationToken))
            throw new InvalidOperationException("Another supplier already uses this company name. Rename it before restoring.");
        supplier.IsDeleted = false; supplier.IsActive = true; supplier.DeletedAt = null; supplier.DeletedBy = null;
        supplier.UpdatedAt = DateTime.UtcNow; supplier.UpdatedBy = userId;
        await _repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static SupplierResponse Map(Supplier x) => new()
    {
        SupplierId = x.SupplierId, CompanyName = x.CompanyName, ContactPerson = x.ContactPerson,
        Mobile = x.Mobile, Email = x.Email, Address = x.Address, VATIN = x.VATIN,
        CRNumber = x.CRNumber, Notes = x.Notes, IsActive = x.IsActive,
        IsDeleted = x.IsDeleted, CreatedAt = x.CreatedAt
    };
}
