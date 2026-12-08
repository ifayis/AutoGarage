namespace AutoGarage.Application.Features.Reports.Common;

public sealed class ReportPagedResponse<TItem, TSummary>
    where TSummary : class, new()
{
    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public DateTime GeneratedAtUtc { get; set; }
        = DateTime.UtcNow;

    public TSummary Summary { get; set; } = new();

    public IReadOnlyList<TItem> Items { get; set; }
        = Array.Empty<TItem>();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages =>
        PageSize > 0
            ? (int)Math.Ceiling(
                TotalCount / (double)PageSize)
            : 0;

    public bool HasPreviousPage =>
        Page > 1 && TotalPages > 0;

    public bool HasNextPage =>
        Page < TotalPages;
}