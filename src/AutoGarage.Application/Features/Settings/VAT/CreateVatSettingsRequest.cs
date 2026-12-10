using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Settings.VAT;

public sealed class CreateVatSettingsRequest
{
    [Required]
    [Range(typeof(decimal), "0", "100")]
    public decimal? VatRate { get; set; }

    [Required]
    public bool? IsEnabled { get; set; }

    [Required]
    public DateOnly? EffectiveFrom { get; set; }
}