using AutoGarage.Application.Features.Settings.Company;
using AutoGarage.Application.Features.Settings.Invoice;
using AutoGarage.Application.Features.Settings.NumberSequences;
using AutoGarage.Application.Features.Settings.System;
using AutoGarage.Application.Features.Settings.VAT;

namespace AutoGarage.Application.Features.Settings.Summary;

public sealed class SettingsSummaryResponse
{
    public CompanySettingsResponse Company { get; set; } =
        new();

    public InvoiceSettingsResponse Invoice { get; set; } =
        new();

    public IReadOnlyList<NumberSequenceResponse>
        NumberSequences
    { get; set; } =
            Array.Empty<NumberSequenceResponse>();

    public VatSettingsResponse? Vat { get; set; }

    public SystemSettingsResponse System { get; set; } =
        new();

    public bool IsVatConfigured => Vat is not null;

    public DateTime GeneratedAtUtc { get; set; }
}