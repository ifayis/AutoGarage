using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Receivables;

public sealed class ReceivableService : IReceivableService
{
    private readonly IReceivableRepository _repository;

    public ReceivableService(
        IReceivableRepository repository)
    {
        _repository = repository;
    }

    public Task<ReceivableSummaryResponse> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        return _repository.GetSummaryAsync(
            cancellationToken);
    }

    public Task<
        ReceivablePagedResponse<CustomerReceivableResponse>>
        GetAllAsync(
            string? search,
            bool outstandingOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 1000000);

        pageSize = Math.Clamp(pageSize, 1, 100);

        search = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim();

        if (search?.Length > 250)
        {
            throw new ArgumentException(
                "Search cannot exceed 250 characters.");
        }

        return _repository.GetAllAsync(
            search,
            outstandingOnly,
            page,
            pageSize,
            cancellationToken);
    }

    public Task<CustomerReceivableResponse?>
        GetByCustomerIdAsync(
            Guid customerId,
            CancellationToken cancellationToken = default)
    {
        ValidateCustomerId(customerId);

        return _repository.GetByCustomerIdAsync(
            customerId,
            cancellationToken);
    }

    public Task<
        ReceivablePagedResponse<ReceivableInvoiceResponse>?>
        GetInvoicesAsync(
            Guid customerId,
            string? paymentStatus,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        ValidateCustomerId(customerId);

        page = Math.Clamp(page, 1, 1000000);

        pageSize = Math.Clamp(pageSize, 1, 100);

        paymentStatus = NormalizePaymentStatus(
            paymentStatus);

        return _repository.GetInvoicesAsync(
            customerId,
            paymentStatus,
            page,
            pageSize,
            cancellationToken);
    }

    public Task<
        ReceivablePagedResponse<ReceivableInvoiceResponse>>
        GetUnassignedInvoicesAsync(
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 1000000);

        pageSize = Math.Clamp(pageSize, 1, 100);

        return _repository.GetUnassignedInvoicesAsync(
            page,
            pageSize,
            cancellationToken);
    }

    private static void ValidateCustomerId(Guid customerId)
    {
        if (customerId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid customer ID.");
        }
    }

    private static string? NormalizePaymentStatus(
        string? paymentStatus)
    {
        if (string.IsNullOrWhiteSpace(paymentStatus))
            return null;

        return paymentStatus.Trim().ToUpperInvariant() switch
        {
            "UNPAID" => PaymentStatuses.Unpaid,

            "PARTIALLYPAID" =>
                PaymentStatuses.PartiallyPaid,

            "PAID" => PaymentStatuses.Paid,

            _ => throw new ArgumentException(
                "Payment status must be Unpaid, " +
                "PartiallyPaid or Paid.")
        };
    }
}