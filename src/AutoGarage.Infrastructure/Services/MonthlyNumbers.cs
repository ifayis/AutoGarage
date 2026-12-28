using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AutoGarage.Infrastructure.Services;

internal static class MonthlyNumbers
{
    // Resolve at allocation time, after the sequence lock. No timer or startup job.
    public static string Resolve(string name, string prefix, DateTime localDate)
        => Matches(name, prefix)
            ? prefix[..4] + localDate.ToString("yyyyMM", CultureInfo.InvariantCulture) + "-"
            : prefix;

    public static bool Matches(string name, string? prefix)
    {
        if (prefix is null || !Regex.IsMatch(prefix, @"\A(INV|PUR)-[0-9]{4}(0[1-9]|1[0-2])-\z"))
            return false;
        return (name == NumberSequenceNames.SalesInvoice && prefix.StartsWith("INV-",StringComparison.Ordinal))
            || (name == NumberSequenceNames.Purchase && prefix.StartsWith("PUR-",StringComparison.Ordinal));
    }

    public static long Include(long highest, string prefix, string number)
    {
        if (string.IsNullOrEmpty(number) || !number.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return highest;
        var suffix = number.AsSpan(prefix.Length).TrimEnd();
        if (suffix.Length == 0) return highest;
        foreach (char c in suffix) if (c < '0' || c > '9') return highest;
        if (!long.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            throw new InvalidOperationException("A saved monthly number exceeds the supported range.");
        return Math.Max(highest,n);
    }

    public static async Task RefreshAsync(AutoGarageDbContext db, NumberSequence row, CancellationToken ct)
    {
        if (!Matches(row.SequenceName, row.Prefix)) return;
        var prefix = Resolve(row.SequenceName, row.Prefix, DateTime.Now);
        row.Prefix = prefix;
        // Allocation and settings writes hold the existing exclusive sequence lock.
        // GET calls use detached rows for preview only. Include every status and padding width.
        long max = 0;
        if (row.SequenceName == NumberSequenceNames.SalesInvoice)
        {
            await foreach (var number in db.Sales.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.InvoiceNumber.StartsWith(prefix)).Select(x => x.InvoiceNumber)
                .AsAsyncEnumerable().WithCancellation(ct))
                max = Include(max, prefix, number);
        }
        else
        {
            await foreach (var number in db.Purchases.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.PurchaseNumber.StartsWith(prefix)).Select(x => x.PurchaseNumber)
                .AsAsyncEnumerable().WithCancellation(ct))
                max = Include(max, prefix, number);
        }
        row.CurrentNumber = max;
    }
}
