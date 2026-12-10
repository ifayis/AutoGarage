using AutoGarage.Application.Features.Settings.Summary;
using AutoGarage.Application.Interfaces.Services;

namespace AutoGarage.Infrastructure.Services;

public sealed class SettingsSummaryService
    : ISettingsSummaryService
{
    private readonly ICompanySettingsService
        _companySettingsService;

    private readonly IInvoiceSettingsService
        _invoiceSettingsService;

    private readonly INumberSequenceService
        _numberSequenceService;

    private readonly IVatSettingsService
        _vatSettingsService;

    private readonly ISystemSettingsService
        _systemSettingsService;

    public SettingsSummaryService(
        ICompanySettingsService companySettingsService,
        IInvoiceSettingsService invoiceSettingsService,
        INumberSequenceService numberSequenceService,
        IVatSettingsService vatSettingsService,
        ISystemSettingsService systemSettingsService)
    {
        _companySettingsService =
            companySettingsService;

        _invoiceSettingsService =
            invoiceSettingsService;

        _numberSequenceService =
            numberSequenceService;

        _vatSettingsService =
            vatSettingsService;

        _systemSettingsService =
            systemSettingsService;
    }

    public async Task<SettingsSummaryResponse> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var company =
            await _companySettingsService.GetAsync(
                cancellationToken);

        var invoice =
            await _invoiceSettingsService.GetAsync(
                cancellationToken);

        var numberSequences =
            await _numberSequenceService.GetAllAsync(
                cancellationToken);

        var vat =
            await _vatSettingsService.GetCurrentAsync(
                cancellationToken);

        var system =
            await _systemSettingsService.GetAsync(
                cancellationToken);

        return new SettingsSummaryResponse
        {
            Company = company,

            Invoice = invoice,

            NumberSequences = numberSequences,

            Vat = vat,

            System = system,

            GeneratedAtUtc = DateTime.UtcNow
        };
    }
}