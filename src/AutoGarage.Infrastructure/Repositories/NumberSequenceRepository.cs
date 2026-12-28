using System.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using AutoGarage.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class NumberSequenceRepository
    : INumberSequenceRepository
{
    private readonly AutoGarageDbContext _context;

    public NumberSequenceRepository(
        AutoGarageDbContext context)
    {
        _context = context;
    }

    // =====================================================
    // GET NUMBER SEQUENCES
    // =====================================================

    public async Task<IReadOnlyList<NumberSequence>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await _context.NumberSequences
            .AsNoTracking()
            .OrderBy(x => x.SequenceName)
            .ToListAsync(cancellationToken);
        foreach (var row in rows)
            await MonthlyNumbers.RefreshAsync(_context, row, cancellationToken);
        return rows;
    }

    // =====================================================
    // UPDATE NUMBER SEQUENCE
    // =====================================================

    public async Task<NumberSequence?> UpdateAsync(
        Guid id,
        string prefix,
        int numberLength,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "Number sequence ID cannot be empty.");
        }

        if (!NumberSequenceGenerator.IsValidPrefix(prefix))
        {
            throw new ArgumentException(
                "Invalid number sequence prefix.");
        }

        if (numberLength <
                NumberSequenceNames.MinimumNumberLength ||
            numberLength >
                NumberSequenceNames.MaximumNumberLength)
        {
            throw new ArgumentException(
                "Invalid number sequence length.");
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var records = await _context.NumberSequences
                .FromSqlInterpolated($@"
                    SELECT *
                    FROM dbo.NumberSequences
                    WITH (TABLOCKX, HOLDLOCK)
                    WHERE NumberSequenceId = {id}")
                .AsTracking()
                .ToListAsync(cancellationToken);

            var sequence = records.SingleOrDefault();

            if (sequence is null)
            {
                await transaction.RollbackAsync(
                    CancellationToken.None);

                return null;
            }

            if (sequence.SequenceName !=
                    NumberSequenceNames.SalesInvoice &&
                sequence.SequenceName !=
                    NumberSequenceNames.Purchase)
            {
                throw new ArgumentException(
                    "Unsupported number sequence.");
            }

            sequence.Prefix = prefix;
            sequence.NumberLength = numberLength;
            await MonthlyNumbers.RefreshAsync(_context, sequence, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return sequence;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }
}