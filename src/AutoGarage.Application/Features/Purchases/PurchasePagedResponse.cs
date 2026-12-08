using AutoGarage.Application.Features.Purchases;

public sealed class PurchasePagedResponse
{
    public IReadOnlyList<PurchaseResponse> Items { get; set; }
        = Array.Empty<PurchaseResponse>();

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }
}