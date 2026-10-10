namespace AutoGarage.Domain.Entities;

public class VatSettings
{
    public long VatSettingsId { get; set; }

    public decimal VatRate { get; set; }

    public bool IsEnabled { get; set; }

    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveTo { get; set; }
}