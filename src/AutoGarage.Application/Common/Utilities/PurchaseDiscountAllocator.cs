
namespace AutoGarage.Application.Common.Utilities;

public static class PurchaseDiscountAllocator
{
    public static IReadOnlyDictionary<Guid, decimal> Allocate(
        IEnumerable<(Guid ProductId, decimal Subtotal)> lines,
        decimal discount)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var items = lines
            .OrderBy(x => x.ProductId)
            .ToArray();

        if (items.Length == 0)
            throw new ArgumentException("Purchase items are required.");

        if (items.Any(x =>
            x.ProductId == Guid.Empty || x.Subtotal < 0m))
        {
            throw new ArgumentException("Invalid purchase item.");
        }

        if (items.Select(x => x.ProductId).Distinct().Count()
            != items.Length)
        {
            throw new ArgumentException("Duplicate products.");
        }

        var total = items.Sum(x => x.Subtotal);

        if (discount < 0m || discount > total)
            throw new ArgumentException("Invalid purchase discount.");

        if (Round(discount) != discount ||
            items.Any(x => Round(x.Subtotal) != x.Subtotal))
        {
            throw new ArgumentException(
                "Amounts must use at most three decimal places.");
        }

        var result = new Dictionary<Guid, decimal>();
        var remaining = discount;

        foreach (var item in items)
        {
            var share = total == 0m
                ? 0m
                : Round(discount * item.Subtotal / total);

            share = Math.Min(share, item.Subtotal);
            share = Math.Min(share, remaining);

            result[item.ProductId] = share;
            remaining -= share;
        }

        for (var i = items.Length - 1;
             i >= 0 && remaining > 0m;
             i--)
        {
            var item = items[i];
            var capacity = item.Subtotal - result[item.ProductId];
            var extra = Math.Min(capacity, remaining);

            result[item.ProductId] += extra;
            remaining -= extra;
        }

        if (remaining != 0m ||
            result.Values.Sum() != discount)
        {
            throw new InvalidOperationException(
                "Purchase discount allocation failed.");
        }

        return result;
    }

    private static decimal Round(decimal amount) =>
        Math.Round(amount, 3, MidpointRounding.AwayFromZero);
}
