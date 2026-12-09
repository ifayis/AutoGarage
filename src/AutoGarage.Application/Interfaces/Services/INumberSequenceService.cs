using AutoGarage.Application.Features.Settings.NumberSequences;

namespace AutoGarage.Application.Interfaces.Services;

public interface INumberSequenceService
{
    Task<IReadOnlyList<NumberSequenceResponse>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<NumberSequenceResponse?> UpdateAsync(
        Guid id,
        UpdateNumberSequenceRequest request,
        CancellationToken cancellationToken = default);
}