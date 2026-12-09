using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface INumberSequenceRepository
{
    Task<IReadOnlyList<NumberSequence>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<NumberSequence?> UpdateAsync(
        Guid id,
        string prefix,
        int numberLength,
        CancellationToken cancellationToken = default);
}