namespace AutoGarage.Domain.Entities;

public class NumberSequence
{
    public Guid NumberSequenceId { get; set; }

    public string SequenceName { get; set; } = string.Empty;

    public string Prefix { get; set; } = string.Empty;

    public long CurrentNumber { get; set; }

    public int NumberLength { get; set; }

    public bool IsActive { get; set; }
}