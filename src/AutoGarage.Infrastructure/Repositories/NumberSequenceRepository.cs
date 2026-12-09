using System.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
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

    public async Task<IReadOnlyList<NumberSequence>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.NumberSequences
            .AsNoTracking()
            .OrderBy(x => x.SequenceName)
            .ToListAsync(cancellationToken);
    }

    public async Task<NumberSequence?> UpdateAsync(
        Guid id,
        string prefix,
        int numberLength,
        CancellationToken cancellationToken = default)
    {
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
                return null;

            sequence.Prefix = prefix;
            sequence.NumberLength = numberLength;

            await _context.SaveChangesAsync(
                cancellationToken);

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