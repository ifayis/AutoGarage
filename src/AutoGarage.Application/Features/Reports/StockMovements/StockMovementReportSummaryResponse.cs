namespace AutoGarage.Application.Features.Reports.StockMovements;

public sealed class StockMovementReportSummaryResponse
{
    public int TotalMovements { get; set; }

    public int TotalIncomingMovements { get; set; }

    public int TotalOutgoingMovements { get; set; }

    public int TotalMixedMovements { get; set; }

    public int TotalZeroQuantityMovements { get; set; }

    public int DistinctProducts { get; set; }

    public long TotalQuantityIn { get; set; }

    public long TotalQuantityOut { get; set; }

    public long NetQuantity =>
        TotalQuantityIn - TotalQuantityOut;

    public decimal TotalIncomingStockValue
    { get; set; }

    public decimal TotalOutgoingStockValue
    { get; set; }

    public decimal NetMovementValue =>
        TotalIncomingStockValue -
        TotalOutgoingStockValue;
}