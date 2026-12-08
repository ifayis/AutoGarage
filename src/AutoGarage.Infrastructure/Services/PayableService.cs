using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Payables;

public sealed class PayableService : IPayableService
{
    private readonly IPayableRepository _repository;

    public PayableService(
        IPayableRepository repository)
    {
        _repository = repository;
    }

    public Task<PayableSummaryResponse> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        return _repository.GetSummaryAsync(
            cancellationToken);
    }

    public Task<
        PayablePagedResponse<SupplierPayableResponse>>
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

    public Task<SupplierPayableResponse?>
        GetBySupplierIdAsync(
            Guid supplierId,
            CancellationToken cancellationToken = default)
    {
        ValidateSupplierId(supplierId);

        return _repository.GetBySupplierIdAsync(
            supplierId,
            cancellationToken);
    }

    public Task<
        PayablePagedResponse<PayablePurchaseResponse>?>
        GetPurchasesAsync(
            Guid supplierId,
            string? paymentStatus,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        ValidateSupplierId(supplierId);

        page = Math.Clamp(page, 1, 1000000);

        pageSize = Math.Clamp(pageSize, 1, 100);

        paymentStatus = NormalizePaymentStatus(
            paymentStatus);

        return _repository.GetPurchasesAsync(
            supplierId,
            paymentStatus,
            page,
            pageSize,
            cancellationToken);
    }

    private static void ValidateSupplierId(
        Guid supplierId)
    {
        if (supplierId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid supplier ID.");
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