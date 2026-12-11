using System.ComponentModel.DataAnnotations;
using AutoGarage.Application.Features.Settings.Company;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class CompanySettingsService
    : ICompanySettingsService
{
    private readonly ICompanySettingsRepository _repository;
    private readonly ICompanyLogoService _logoService;

    public CompanySettingsService(
        ICompanySettingsRepository repository,
        ICompanyLogoService logoService)
    {
        _repository = repository;
        _logoService = logoService;
    }

    public async Task<CompanySettingsResponse> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var company = await _repository.GetAsync(
            cancellationToken);

        if (company == null)
        {
            return new CompanySettingsResponse
            {
                CompanySettingsId = Guid.Empty,
                CompanyName = "AutoGarage",
                Country = "Sultanate of Oman",
                IsActive = true
            };
        }

        return MapResponse(company);
    }

    public async Task<CompanySettingsResponse> UpdateAsync(
        UpdateCompanySettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyName = NormalizeRequired(
            request.CompanyName,
            "Company name",
            250);

        var arabicCompanyName = NormalizeOptional(
            request.ArabicCompanyName,
            "Arabic company name",
            250);

        var phone1 = NormalizeOptional(
            request.Phone1,
            "Phone 1",
            30);

        var phone2 = NormalizeOptional(
            request.Phone2,
            "Phone 2",
            30);

        var email = NormalizeOptional(
            request.Email,
            "Email",
            250);

        if (email != null &&
            !new EmailAddressAttribute().IsValid(email))
        {
            throw new ArgumentException(
                "Invalid email address.");
        }

        var crNumber = NormalizeOptional(
            request.CRNumber,
            "CR number",
            50);

        var vatin = NormalizeOptional(
            request.VATIN,
            "VATIN",
            50);

        var poBox = NormalizeOptional(
            request.POBox,
            "PO Box",
            30);

        var postalCode = NormalizeOptional(
            request.PostalCode,
            "Postal code",
            20);

        var addressLine1 = NormalizeOptional(
            request.AddressLine1,
            "Address line 1",
            250);

        var addressLine2 = NormalizeOptional(
            request.AddressLine2,
            "Address line 2",
            250);

        var city = NormalizeOptional(
            request.City,
            "City",
            100);

        // Bank details

        var bankName = NormalizeOptional(
            request.BankName,
            "Bank name",
            150);

        var bankAccountNumber = NormalizeOptional(
            request.BankAccountNumber,
            "Bank account number",
            50);

        var bankAccountHolderName = NormalizeOptional(
            request.BankAccountHolderName,
            "Bank account holder name",
            250);

        ValidateBankDetails(
            bankName,
            bankAccountNumber,
            bankAccountHolderName);

        var company = await _repository.UpdateAsync(
            entity =>
            {
                entity.CompanyName = companyName;

                entity.ArabicCompanyName = arabicCompanyName;

                entity.Phone1 = phone1;

                entity.Phone2 = phone2;

                entity.Email = email;

                entity.CRNumber = crNumber;

                entity.VATIN = vatin;

                entity.POBox = poBox;

                entity.PostalCode = postalCode;

                entity.AddressLine1 = addressLine1;

                entity.AddressLine2 = addressLine2;

                entity.City = city;

                entity.BankName = bankName;

                entity.BankAccountNumber =
                    bankAccountNumber;

                entity.BankAccountHolderName =
                    bankAccountHolderName;
            },
            cancellationToken);

        return MapResponse(company);
    }

    private CompanySettingsResponse MapResponse(
        CompanySettings company)
    {
        var hasLogo = _logoService.Exists(
            company.LogoPath);

        return new CompanySettingsResponse
        {
            CompanySettingsId = company.CompanySettingsId,

            CompanyName = company.CompanyName,

            ArabicCompanyName = company.ArabicCompanyName,

            Phone1 = company.Phone1,

            Phone2 = company.Phone2,

            Email = company.Email,

            CRNumber = company.CRNumber,

            VATIN = company.VATIN,

            POBox = company.POBox,

            PostalCode = company.PostalCode,

            AddressLine1 = company.AddressLine1,

            AddressLine2 = company.AddressLine2,

            City = company.City,

            Country = company.Country,

            BankName = company.BankName,

            BankAccountNumber =
                company.BankAccountNumber,

            BankAccountHolderName =
                company.BankAccountHolderName,

            HasLogo = hasLogo,

            LogoUrl = hasLogo
                ? "/api/v1/settings/company/logo"
                : null,

            IsActive = company.IsActive,

            CurrencyCode = "OMR",

            CurrencyDecimalPlaces = 3,

            TimeZone = "Asia/Muscat",

            CreatedAt = company.CreatedAt,

            UpdatedAt = company.UpdatedAt
        };
    }

    private static void ValidateBankDetails(
        string? bankName,
        string? accountNumber,
        string? accountHolderName)
    {
        var hasAnyBankDetails =
            bankName != null ||
            accountNumber != null ||
            accountHolderName != null;

        if (!hasAnyBankDetails)
            return;

        if (bankName == null)
        {
            throw new ArgumentException(
                "Bank name is required when bank details are provided.");
        }

        if (accountNumber == null)
        {
            throw new ArgumentException(
                "Bank account number is required.");
        }

        if (accountHolderName == null)
        {
            throw new ArgumentException(
                "Bank account holder name is required.");
        }
    }

    private static string NormalizeRequired(
        string? value,
        string fieldName,
        int maxLength)
    {
        var normalized = NormalizeOptional(
            value,
            fieldName,
            maxLength);

        if (normalized == null)
        {
            throw new ArgumentException(
                $"{fieldName} is required.");
        }

        return normalized;
    }

    private static string? NormalizeOptional(
        string? value,
        string fieldName,
        int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var normalized = value.Trim();

        if (normalized.Length > maxLength)
        {
            throw new ArgumentException(
                $"{fieldName} must not exceed " +
                $"{maxLength} characters.");
        }

        if (normalized.Any(char.IsControl))
        {
            throw new ArgumentException(
                $"{fieldName} contains invalid characters.");
        }

        return normalized;
    }
}