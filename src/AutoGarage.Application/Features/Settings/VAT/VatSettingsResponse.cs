namespace AutoGarage.Application.Features.Settings.VAT;

public sealed class VatSettingsResponse
{
    public Guid VatSettingsId { get; set; }

    public decimal VatRate { get; set; }

    public bool IsEnabled { get; set; }

    public decimal EffectiveVatRate =>
        IsEnabled ? VatRate : 0m;

    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveTo { get; set; }

    public bool IsCurrent { get; set; }

    public bool IsScheduled { get; set; }

    public bool IsExpired { get; set; }

    public string Status { get; set; } = string.Empty;

    public string CurrencyCode { get; set; } = "OMR";
}