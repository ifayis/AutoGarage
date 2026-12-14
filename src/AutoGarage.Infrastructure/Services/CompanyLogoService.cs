using AutoGarage.Application.Features.Settings.Company;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.Extensions.Configuration;
using SkiaSharp;

namespace AutoGarage.Infrastructure.Services;

public sealed class CompanyLogoService
    : ICompanyLogoService
{
    private const int MaxUploadSize = 2 * 1024 * 1024;

    private const int MaxDimension = 2048;

    private const string LogoUrl =
        "/api/v1/settings/company/logo";

    private readonly ICompanySettingsRepository _repository;

    private readonly string _storageDirectory;

    public CompanyLogoService(
        ICompanySettingsRepository repository,
        IConfiguration configuration)
    {
        _repository = repository;

        var configuredPath =
            configuration["FileStorage:RootPath"];

        var rootPath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "AutoGarage")
            : configuredPath.Trim();

        if (!Path.IsPathFullyQualified(rootPath))
        {
            throw new InvalidOperationException(
                "File storage root must be an absolute path.");
        }

        _storageDirectory = Path.GetFullPath(
            Path.Combine(rootPath, "company-logos"));
    }

    // =====================================================
    // UPLOAD / REPLACE LOGO
    // =====================================================

    public async Task<CompanyLogoResponse> UploadAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!content.CanRead)
        {
            throw new ArgumentException(
                "The uploaded file cannot be read.");
        }

        using var input = new MemoryStream();

        var buffer = new byte[81920];

        int bytesRead;

        while ((bytesRead = await content.ReadAsync(
                   buffer.AsMemory(),
                   cancellationToken)) > 0)
        {
            if (input.Length + bytesRead > MaxUploadSize)
            {
                throw new ArgumentException(
                    "Logo file size must not exceed 2 MB.");
            }

            await input.WriteAsync(
                buffer.AsMemory(0, bytesRead),
                cancellationToken);
        }

        if (input.Length == 0)
        {
            throw new ArgumentException(
                "The uploaded logo is empty.");
        }

        // Validate and normalize the uploaded image.

        var normalized = NormalizeLogo(
            input.ToArray(),
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        Directory.CreateDirectory(_storageDirectory);

        var fileName = $"{Guid.NewGuid():N}.png";

        var filePath = Path.Combine(
            _storageDirectory,
            fileName);

        // Write a complete new image before updating SQL Server.
        // Existing logo files are never overwritten.

        try
        {
            await using var output = new FileStream(
                filePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);

            await output.WriteAsync(
                normalized.Bytes.AsMemory(),
                cancellationToken);

            await output.FlushAsync(
                cancellationToken);
        }
        catch
        {
            TryDeleteIncompleteFile(filePath);

            throw;
        }

        // Store only the generated filename in SQL Server.
        // Do not store absolute physical paths.

        await _repository.UpdateAsync(
            company =>
            {
                company.LogoPath = fileName;
            },
            cancellationToken);

        return new CompanyLogoResponse
        {
            HasLogo = true,

            LogoUrl = LogoUrl,

            ContentType = "image/png",

            FileSize = normalized.Bytes.LongLength,

            Width = normalized.Width,

            Height = normalized.Height
        };
    }

    // =====================================================
    // GET COMPANY LOGO
    // =====================================================

    public async Task<byte[]?> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var company = await _repository.GetAsync(
            cancellationToken);

        var filePath = ResolveLogoPath(
            company?.LogoPath);

        if (filePath == null)
            return null;

        try
        {
            return await File.ReadAllBytesAsync(
                filePath,
                cancellationToken);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    // =====================================================
    // REMOVE COMPANY LOGO
    // =====================================================

    public async Task<bool> DeleteAsync(
        CancellationToken cancellationToken = default)
    {
        var company = await _repository.GetAsync(
            cancellationToken);

        if (company == null ||
            string.IsNullOrWhiteSpace(company.LogoPath))
        {
            return false;
        }

        await _repository.UpdateAsync(
            entity =>
            {
                entity.LogoPath = null;
            },
            cancellationToken);

        return true;
    }

    // =====================================================
    // CHECK LOGO AVAILABILITY
    // =====================================================

    public bool Exists(string? logoPath)
    {
        var filePath = ResolveLogoPath(logoPath);

        return filePath != null &&
               File.Exists(filePath);
    }

    // =====================================================
    // IMAGE VALIDATION AND NORMALIZATION
    // =====================================================

    private static (
        byte[] Bytes,
        int Width,
        int Height) NormalizeLogo(
        byte[] uploadedBytes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var data = SKData.CreateCopy(uploadedBytes);

        using var codec = SKCodec.Create(data);

        if (codec == null)
        {
            throw new ArgumentException(
                "The uploaded file is not a supported image.");
        }

        // Validate the actual encoded image format.
        // Do not rely on the filename or MIME type.

        if (codec.EncodedFormat != SKEncodedImageFormat.Png &&
            codec.EncodedFormat != SKEncodedImageFormat.Jpeg)
        {
            throw new ArgumentException(
                "Only PNG and JPEG images are supported.");
        }

        var width = codec.Info.Width;

        var height = codec.Info.Height;

        // Validate dimensions before allocating pixel memory.

        if (width <= 0 ||
            height <= 0 ||
            width > MaxDimension ||
            height > MaxDimension)
        {
            throw new ArgumentException(
                "Logo dimensions must not exceed " +
                "2048 x 2048 pixels.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        // RGBA preserves transparency in PNG images.

        var alphaType =
            codec.Info.AlphaType == SKAlphaType.Opaque
                ? SKAlphaType.Opaque
                : SKAlphaType.Premul;

        var imageInfo = new SKImageInfo(
            width,
            height,
            SKColorType.Rgba8888,
            alphaType);

        using var bitmap = new SKBitmap(imageInfo);

        var pixels = bitmap.GetPixels();

        if (pixels == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "Unable to allocate memory for the logo.");
        }

        // Decode the first image frame.
        // Reject incomplete or invalid image data.

        var decodeResult = codec.GetPixels(
            imageInfo,
            pixels);

        if (decodeResult != SKCodecResult.Success)
        {
            throw new ArgumentException(
                "The uploaded image is corrupted or invalid.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var image = SKImage.FromBitmap(bitmap);

        if (image == null)
        {
            throw new InvalidOperationException(
                "Unable to process the uploaded logo.");
        }

        // Normalize all supported uploads to PNG.
        // The original image dimensions are preserved.

        using var encoded = image.Encode(
            SKEncodedImageFormat.Png,
            100);

        if (encoded == null || encoded.Size == 0)
        {
            throw new InvalidOperationException(
                "Unable to convert the uploaded logo to PNG.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        return (
            encoded.ToArray(),
            width,
            height);
    }

    // =====================================================
    // PRIVATE HELPERS
    // =====================================================

    private string? ResolveLogoPath(string? logoPath)
    {
        if (string.IsNullOrWhiteSpace(logoPath))
            return null;

        if (!string.Equals(
                Path.GetExtension(logoPath),
                ".png",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var fileNameWithoutExtension =
            Path.GetFileNameWithoutExtension(logoPath);

        if (!Guid.TryParseExact(
                fileNameWithoutExtension,
                "N",
                out var fileId))
        {
            return null;
        }

        var expectedFileName =
            $"{fileId:N}.png";

        if (!string.Equals(
                logoPath,
                expectedFileName,
                StringComparison.Ordinal))
        {
            return null;
        }

        return Path.Combine(
            _storageDirectory,
            expectedFileName);
    }

    private static void TryDeleteIncompleteFile(
        string filePath)
    {
        try
        {
            File.Delete(filePath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}