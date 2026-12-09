namespace AutoGarage.Application.Features.Settings.Company;

public sealed class CompanyLogoResponse
{
    public bool HasLogo { get; set; }

    public string? LogoUrl { get; set; }

    public string? ContentType { get; set; }

    public long FileSize { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }
}