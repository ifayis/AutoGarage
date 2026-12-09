using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Settings.NumberSequences;

public sealed class UpdateNumberSequenceRequest
{
    [Required]
    [MaxLength(20)]
    public string Prefix { get; set; } = string.Empty;

    [Range(1, 18)]
    public int NumberLength { get; set; } = 8;
}