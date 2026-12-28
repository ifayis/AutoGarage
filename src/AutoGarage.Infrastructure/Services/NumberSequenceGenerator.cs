using System.Globalization;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Services;

public static class NumberSequenceGenerator
{
    public static async Task<string> GenerateNextAsync(
        AutoGarageDbContext context,
        string sequenceName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException(
                "Number allocation requires an active transaction.");
        }

        var defaultPrefix = sequenceName switch
        {
            NumberSequenceNames.SalesInvoice =>
                NumberSequenceNames.DefaultSalesPrefix,

            NumberSequenceNames.Purchase =>
                NumberSequenceNames.DefaultPurchasePrefix,

            _ => throw new ArgumentException(
                "Unsupported number sequence.")
        };

        var records = await context.Set<NumberSequence>()
            .FromSqlInterpolated($@"
                SELECT *
                FROM dbo.NumberSequences
                WITH (TABLOCKX, HOLDLOCK)
                WHERE SequenceName = {sequenceName}")
            .AsTracking()
            .ToListAsync(cancellationToken);

        if (records.Count > 1)
        {
            throw new InvalidOperationException(
                $"Multiple records exist for sequence '{sequenceName}'.");
        }

        var sequence = records.SingleOrDefault();

        if (sequence == null)
        {
            sequence = new NumberSequence
            {
                NumberSequenceId = Guid.NewGuid(),

                SequenceName = sequenceName,

                Prefix = defaultPrefix,

                CurrentNumber = 0,

                NumberLength =
                    NumberSequenceNames.DefaultNumberLength,

                IsActive = true
            };

            context.Set<NumberSequence>().Add(sequence);
        }

        if (!sequence.IsActive)
        {
            throw new InvalidOperationException(
                $"Sequence '{sequenceName}' is inactive.");
        }

        if (sequence.CurrentNumber < 0)
        {
            throw new InvalidOperationException(
                "The sequence counter cannot be negative.");
        }

        if (sequence.NumberLength <
                NumberSequenceNames.MinimumNumberLength ||
            sequence.NumberLength >
                NumberSequenceNames.MaximumNumberLength)
        {
            throw new InvalidOperationException(
                "The sequence number length is invalid.");
        }

        if (!IsValidPrefix(sequence.Prefix))
        {
            throw new InvalidOperationException(
                "The configured sequence prefix is invalid.");
        }

        await MonthlyNumbers.RefreshAsync(context, sequence, cancellationToken);

        // Include soft-deleted transactions when checking
        // whether a number has already been used.

        const int maxAttempts = 10000;

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            if (sequence.CurrentNumber == long.MaxValue)
            {
                throw new InvalidOperationException(
                    "The number sequence has reached its limit.");
            }

            sequence.CurrentNumber++;

            var candidate = FormatNumber(
                sequence.Prefix,
                sequence.CurrentNumber,
                sequence.NumberLength);

            var exists = sequenceName switch
            {
                NumberSequenceNames.SalesInvoice =>
                    await context.Sales
                        .IgnoreQueryFilters()
                        .AnyAsync(
                            x => x.InvoiceNumber == candidate,
                            cancellationToken),

                NumberSequenceNames.Purchase =>
                    await context.Purchases
                        .IgnoreQueryFilters()
                        .AnyAsync(
                            x => x.PurchaseNumber == candidate,
                            cancellationToken),

                _ => throw new InvalidOperationException(
                    "Unsupported number sequence.")
            };

            if (!exists)
            {
                // Do not call SaveChanges or Commit here.
                // The calling repository owns the transaction.

                return candidate;
            }
        }

        throw new InvalidOperationException(
            "Unable to allocate an unused transaction number. " +
            "The sequence requires administrative review.");
    }

    public static string FormatNumber(
        string prefix,
        long number,
        int numberLength)
    {
        return string.Concat(
            prefix,
            number.ToString(
                $"D{numberLength}",
                CultureInfo.InvariantCulture));
    }

    public static bool IsValidPrefix(string? prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            return false;

        if (prefix.Length >
            NumberSequenceNames.MaximumPrefixLength)
        {
            return false;
        }


        if (!prefix.EndsWith("-", StringComparison.Ordinal))
            return false;

        if (prefix.Length < 2)
            return false;

        if (prefix[0] < 'A' || prefix[0] > 'Z')
            return false;

        return prefix.All(character =>
            (character >= 'A' && character <= 'Z') ||
            (character >= '0' && character <= '9') ||
            character == '-');
    }
}