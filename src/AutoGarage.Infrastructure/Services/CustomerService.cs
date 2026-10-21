
using System.Net.Mail;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Features.Customers;

public sealed class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _repository;

    public CustomerService(ICustomerRepository repository)
    {
        _repository = repository;
    }

    public async Task<CustomerPagedResponse> GetAllAsync(
        string? search,
        bool includeDeleted,
        bool? isActive,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _repository.GetAllAsync(
            search,
            includeDeleted,
            isActive,
            page,
            pageSize,
            cancellationToken);

        return new CustomerPagedResponse
        {
            Items = result.Items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task<CustomerResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var customer = await _repository.GetByIdAsync(
            id,
            includeDeleted: false,
            cancellationToken: cancellationToken);

        return customer is null ? null : Map(customer);
    }

    public async Task<CustomerResponse> CreateAsync(
        CustomerCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var values = NormalizeAndValidate(
            request.CustomerName,
            request.Email,
            request.MobileNumber,
            request.Address,
            request.VATIN,
            request.Notes);

        if (await _repository.DuplicateExistsAsync(
                values.Email,
                values.MobileNumber,
                cancellationToken: cancellationToken))
        {
            throw new ArgumentException(
                "A customer with this email or mobile number already exists.");
        }

        var now = DateTime.Now;

        var customer = new Customer
        {
            CustomerId = Guid.NewGuid(),
            CustomerName = values.CustomerName,
            Email = values.Email,
            MobileNumber = values.MobileNumber,
            Address = values.Address,
            VATIN = values.VATIN,
            Notes = values.Notes,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
            IsDeleted = false,
            DeletedAt = null
        };

        await _repository.AddAsync(customer, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return Map(customer);
    }

    public async Task<CustomerResponse?> UpdateAsync(
        Guid id,
        CustomerUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var customer = await _repository.GetByIdAsync(
            id,
            includeDeleted: false,
            cancellationToken: cancellationToken);

        if (customer is null)
            return null;

        var values = NormalizeAndValidate(
            request.CustomerName,
            request.Email,
            request.MobileNumber,
            request.Address,
            request.VATIN,
            request.Notes);

        if (await _repository.DuplicateExistsAsync(
                values.Email,
                values.MobileNumber,
                id,
                cancellationToken))
        {
            throw new ArgumentException(
                "Another customer with this email or mobile number already exists.");
        }

        customer.CustomerName = values.CustomerName;
        customer.Email = values.Email;
        customer.MobileNumber = values.MobileNumber;
        customer.Address = values.Address;
        customer.VATIN = values.VATIN;
        customer.Notes = values.Notes;
        customer.IsActive = request.IsActive;
        customer.UpdatedAt = DateTime.Now;

        await _repository.SaveChangesAsync(cancellationToken);

        return Map(customer);
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var customer = await _repository.GetByIdAsync(
            id,
            includeDeleted: false,
            cancellationToken: cancellationToken);

        if (customer is null)
            return false;

        customer.IsDeleted = true;
        customer.IsActive = false;
        customer.DeletedAt = DateTime.Now;
        customer.UpdatedAt = DateTime.Now;

        await _repository.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> RestoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var customer = await _repository.GetByIdAsync(
            id,
            includeDeleted: true,
            cancellationToken: cancellationToken);

        if (customer is null || !customer.IsDeleted)
            return false;

        if (await _repository.DuplicateExistsAsync(
                customer.Email,
                customer.MobileNumber,
                id,
                cancellationToken))
        {
            throw new ArgumentException(
                "This customer cannot be restored because another customer uses the same email or mobile number.");
        }

        customer.IsDeleted = false;
        customer.DeletedAt = null;
        customer.IsActive = true;
        customer.UpdatedAt = DateTime.Now;

        await _repository.SaveChangesAsync(cancellationToken);

        return true;
    }

    private static (
        string CustomerName,
        string? Email,
        string? MobileNumber,
        string? Address,
        string? VATIN,
        string? Notes) NormalizeAndValidate(
        string? customerName,
        string? email,
        string? mobileNumber,
        string? address,
        string? vatin,
        string? notes)
    {
        var name = customerName?.Trim();

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Customer name is required.");

        if (name.Length > 200)
            throw new ArgumentException("Customer name is too long.");

        email = NormalizeOptional(email);
        mobileNumber = NormalizeOptional(mobileNumber);
        address = NormalizeOptional(address);
        vatin = NormalizeOptional(vatin);
        notes = NormalizeOptional(notes);

        if (email is not null)
        {
            if (email.Length > 254)
                throw new ArgumentException("Email is too long.");

            try
            {
                var parsed = new MailAddress(email);

                if (!string.Equals(
                        parsed.Address,
                        email,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(
                        "Enter a valid email address.");
                }
            }
            catch (FormatException)
            {
                throw new ArgumentException(
                    "Enter a valid email address.");
            }
        }

        if (mobileNumber is not null && mobileNumber.Length > 30)
            throw new ArgumentException("Mobile number is too long.");

        if (address is not null && address.Length > 500)
            throw new ArgumentException("Address is too long.");

        if (vatin is not null && vatin.Length > 50)
            throw new ArgumentException("VATIN is too long.");

        if (notes is not null && notes.Length > 1000)
            throw new ArgumentException("Notes are too long.");

        return (
            name,
            email,
            mobileNumber,
            address,
            vatin,
            notes);
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    private static CustomerResponse Map(Customer customer)
    {
        return new CustomerResponse
        {
            CustomerId = customer.CustomerId,
            CustomerName = customer.CustomerName,
            Email = customer.Email,
            MobileNumber = customer.MobileNumber,
            Address = customer.Address,
            VATIN = customer.VATIN,
            Notes = customer.Notes,
            IsActive = customer.IsActive,
            CreatedAt = customer.CreatedAt,
            UpdatedAt = customer.UpdatedAt,
            IsDeleted = customer.IsDeleted,
            DeletedAt = customer.DeletedAt
        };
    }
}
