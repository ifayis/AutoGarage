using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.Purchases;

public sealed class PurchaseReportRequest
    : ReportDatePagedRequest
{
    public Guid? SupplierId { get; set; }

    public Guid? ProductId { get; set; }

    public string? PaymentStatus { get; set; }
}