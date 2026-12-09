namespace AutoGarage.Application.Features.Settings.NumberSequences;

public sealed class NumberSequenceResponse
{
    public Guid NumberSequenceId { get; set; }

    public string SequenceName { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Prefix { get; set; } = string.Empty;

    public long CurrentNumber { get; set; }

    public int NumberLength { get; set; }

    public bool IsActive { get; set; }

    public string? NextNumberPreview { get; set; }

    public bool IsConfigured { get; set; }

    public bool IsExhausted { get; set; }
}