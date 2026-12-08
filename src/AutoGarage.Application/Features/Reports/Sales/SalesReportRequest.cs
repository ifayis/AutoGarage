using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.Sales;

public sealed class SalesReportRequest
    : ReportDatePagedRequest
{
    public Guid? CustomerId { get; set; }

    public Guid? ProductId { get; set; }

    public string? PaymentStatus { get; set; }

    public bool UnassignedCustomerOnly { get; set; }
}