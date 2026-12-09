using AutoGarage.Application.Features.Settings.NumberSequences;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Constants;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class NumberSequenceService
    : INumberSequenceService
{
    private readonly INumberSequenceRepository _repository;

    public NumberSequenceService(
        INumberSequenceRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<NumberSequenceResponse>>
        GetAllAsync(
            CancellationToken cancellationToken = default)
    {
        var sequences = await _repository.GetAllAsync(
            cancellationToken);

        return sequences.Select(Map).ToList();
    }

    public async Task<NumberSequenceResponse?> UpdateAsync(
        Guid id,
        UpdateNumberSequenceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "A valid number sequence ID is required.");
        }

        var prefix = request.Prefix?
            .Trim()
            .ToUpperInvariant();

        if (!NumberSequenceGenerator.IsValidPrefix(prefix))
        {
            throw new ArgumentException(
                "Prefix must start with a letter, end with " +
                "a hyphen and contain only letters, numbers " +
                "and hyphens. Maximum length is 20.");
        }

        if (request.NumberLength <
                NumberSequenceNames.MinimumNumberLength ||
            request.NumberLength >
                NumberSequenceNames.MaximumNumberLength)
        {
            throw new ArgumentException(
                "Number length must be between 1 and 18.");
        }

        var sequence = await _repository.UpdateAsync(
            id,
            prefix!,
            request.NumberLength,
            cancellationToken);

        return sequence is null
            ? null
            : Map(sequence);
    }

    private static NumberSequenceResponse Map(
        NumberSequence sequence)
    {
        var exhausted =
            sequence.CurrentNumber == long.MaxValue;

        var configured =
            NumberSequenceGenerator.IsValidPrefix(
                sequence.Prefix)
            && sequence.CurrentNumber >= 0
            && sequence.NumberLength >=
                NumberSequenceNames.MinimumNumberLength
            && sequence.NumberLength <=
                NumberSequenceNames.MaximumNumberLength;

        return new NumberSequenceResponse
        {
            NumberSequenceId =
                sequence.NumberSequenceId,

            SequenceName =
                sequence.SequenceName,

            DisplayName = sequence.SequenceName switch
            {
                NumberSequenceNames.SalesInvoice =>
                    "Sales Invoice",

                NumberSequenceNames.Purchase =>
                    "Purchase Number",

                _ => sequence.SequenceName
            },

            Prefix = sequence.Prefix,

            CurrentNumber = sequence.CurrentNumber,

            NumberLength = sequence.NumberLength,

            IsActive = sequence.IsActive,

            IsConfigured = configured,

            IsExhausted = exhausted,

            NextNumberPreview =
                sequence.IsActive &&
                configured &&
                !exhausted

                ? NumberSequenceGenerator.FormatNumber(
                    sequence.Prefix,
                    sequence.CurrentNumber + 1,
                    sequence.NumberLength)

                : null
        };
    }
}