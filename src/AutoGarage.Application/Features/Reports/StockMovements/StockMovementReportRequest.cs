using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.StockMovements;

public sealed class StockMovementReportRequest
    : ReportDatePagedRequest
{
    public Guid? ProductId { get; set; }

    public Guid? CategoryId { get; set; }

    public Guid? InventoryLotId { get; set; }

    public string? MovementType { get; set; }

    public string? ReferenceType { get; set; }

    public Guid? ReferenceId { get; set; }

    public string? Direction { get; set; }
}