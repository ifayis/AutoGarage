using AutoGarage.Application.Features.Vehicles;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Infrastructure.Services;

public sealed class VehicleService : IVehicleService
{
    private readonly IVehicleRepository _vehicleRepository;

    private const int MaxRegistrationLength = 50;
    private const int MaxManufacturerLength = 100;
    private const int MaxVehicleNameLength = 150;
    private const int MinModelYear = 1900;
    private const int MaxNotesLength = 1000;
    private const int MaxSearchLength = 150;
    private const int MaxPageSize = 100;

    public VehicleService(
        IVehicleRepository vehicleRepository)
    {
        _vehicleRepository = vehicleRepository;
    }

    // =====================================================
    // GET ALL VEHICLES
    // =====================================================

    public async Task<VehicleListResponse> GetAllAsync(
        VehicleQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidatePagination(
            request.Page,
            request.PageSize);

        ValidateDateRange(
            request.FromDate,
            request.ToDate);

        if (request.Model.HasValue)
        {
            ValidateModelYear(request.Model);
        }

        var normalizedRequest = new VehicleQueryRequest
        {
            Search = NormalizeOptionalText(
                request.Search,
                MaxSearchLength,
                "Search"),

            Manufacturer = NormalizeOptionalText(
                request.Manufacturer,
                MaxManufacturerLength,
                "Manufacturer"),

            VehicleName = NormalizeOptionalText(
                request.VehicleName,
                MaxVehicleNameLength,
                "Vehicle name"),

            Model = request.Model,

            FromDate = request.FromDate,
            ToDate = request.ToDate,

            IsActive = request.IsActive,
            IncludeDeleted = request.IncludeDeleted,

            Page = request.Page,
            PageSize = request.PageSize
        };

        return await _vehicleRepository.GetAllAsync(
            normalizedRequest,
            cancellationToken);
    }

    // =====================================================
    // GET VEHICLE BY ID
    // =====================================================

    public async Task<VehicleResponse?> GetByIdAsync(
        Guid vehicleId,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        ValidateId(vehicleId, "Vehicle ID");

        return await _vehicleRepository.GetByIdAsync(
            vehicleId,
            includeDeleted,
            cancellationToken);
    }

    // =====================================================
    // LOOKUP BY REGISTRATION NUMBER
    // =====================================================

    public async Task<VehicleResponse?>
        GetByRegistrationNumberAsync(
            string registrationNumber,
            bool includeDeleted = false,
            CancellationToken cancellationToken = default)
    {
        var normalizedRegistration =
            NormalizeRegistrationNumber(
                registrationNumber);

        return await _vehicleRepository
            .GetByRegistrationNumberAsync(
                normalizedRegistration,
                includeDeleted,
                cancellationToken);
    }

    // =====================================================
    // MANUFACTURER, VEHICLE NAME AND MODEL SUGGESTIONS
    // =====================================================

    public async Task<VehicleSuggestionsResponse>
        GetSuggestionsAsync(
            string? manufacturer = null,
            string? vehicleName = null,
            CancellationToken cancellationToken = default)
    {
        manufacturer = NormalizeOptionalText(
            manufacturer,
            MaxManufacturerLength,
            "Manufacturer");

        vehicleName = NormalizeOptionalText(
            vehicleName,
            MaxVehicleNameLength,
            "Vehicle name");

        return await _vehicleRepository.GetSuggestionsAsync(
            manufacturer,
            vehicleName,
            cancellationToken);
    }

    // =====================================================
    // CREATE VEHICLE AND FIRST VISIT
    // =====================================================

    public async Task<VehicleResponse> CreateAsync(
        CreateVehicleRequest request,
        long? createdBy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var registrationNumber =
            NormalizeRegistrationNumber(
                request.RegistrationNumber);

        var manufacturer = NormalizeRequiredText(
            request.Manufacturer,
            MaxManufacturerLength,
            "Manufacturer");

        var vehicleName = NormalizeRequiredText(
            request.VehicleName,
            MaxVehicleNameLength,
            "Vehicle name");

        var model = ValidateModelYear(request.Model);

        var odometer = ValidateOdometer(
            request.Odometer);

        var visitDate = ResolveVisitDate(
            request.VisitDate);

        var notes = NormalizeOptionalText(
            request.Notes,
            MaxNotesLength,
            "Service notes");

        var now = DateTime.UtcNow;

        var vehicle = new Vehicle
        {
            VehicleId = Guid.NewGuid(),

            RegistrationNumber = registrationNumber,

            Manufacturer = manufacturer,
            VehicleName = vehicleName,
            Model = model,

            Odometer = odometer,
            LastVisitedAt = visitDate,

            IsActive = true,
            IsDeleted = false,

            CreatedAt = now,
            CreatedBy = createdBy
        };

        var firstVisit = new VehicleVisit
        {
            VehicleVisitId = Guid.NewGuid(),
            VehicleId = vehicle.VehicleId,

            VisitDate = visitDate,
            Odometer = odometer,
            Notes = notes,

            CreatedAt = now,
            CreatedBy = createdBy
        };

        return await _vehicleRepository.CreateAsync(
            vehicle,
            firstVisit,
            cancellationToken);
    }

    // =====================================================
    // UPDATE VEHICLE DETAILS
    // =====================================================

    public async Task<VehicleResponse?> UpdateAsync(
        Guid vehicleId,
        UpdateVehicleRequest request,
        long? updatedBy,
        CancellationToken cancellationToken = default)
    {
        ValidateId(vehicleId, "Vehicle ID");

        ArgumentNullException.ThrowIfNull(request);

        var registrationNumber =
            NormalizeRegistrationNumber(
                request.RegistrationNumber);

        var manufacturer = NormalizeRequiredText(
            request.Manufacturer,
            MaxManufacturerLength,
            "Manufacturer");

        var vehicleName = NormalizeRequiredText(
            request.VehicleName,
            MaxVehicleNameLength,
            "Vehicle name");

        var model = ValidateModelYear(request.Model);

        if (!request.IsActive.HasValue)
        {
            throw new ArgumentException(
                "Vehicle active status is required.");
        }

        return await _vehicleRepository.UpdateAsync(
            vehicleId,
            registrationNumber,
            manufacturer,
            vehicleName,
            model,
            request.IsActive.Value,
            updatedBy,
            cancellationToken);
    }

    // =====================================================
    // SOFT DELETE VEHICLE
    // =====================================================

    public async Task<bool> DeleteAsync(
        Guid vehicleId,
        long? deletedBy,
        CancellationToken cancellationToken = default)
    {
        ValidateId(vehicleId, "Vehicle ID");

        return await _vehicleRepository.DeleteAsync(
            vehicleId,
            deletedBy,
            cancellationToken);
    }

    // =====================================================
    // RESTORE VEHICLE
    // =====================================================

    public async Task<VehicleResponse?> RestoreAsync(
        Guid vehicleId,
        long? restoredBy,
        CancellationToken cancellationToken = default)
    {
        ValidateId(vehicleId, "Vehicle ID");

        return await _vehicleRepository.RestoreAsync(
            vehicleId,
            restoredBy,
            cancellationToken);
    }

    // =====================================================
    // GET VEHICLE VISIT HISTORY
    // =====================================================

    public async Task<VehicleVisitListResponse?> GetVisitsAsync(
        Guid vehicleId,
        VehicleVisitQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateId(vehicleId, "Vehicle ID");

        ArgumentNullException.ThrowIfNull(request);

        ValidatePagination(
            request.Page,
            request.PageSize);

        ValidateDateRange(
            request.FromDate,
            request.ToDate);

        return await _vehicleRepository.GetVisitsAsync(
            vehicleId,
            request,
            cancellationToken);
    }

    // =====================================================
    // GET INDIVIDUAL VEHICLE VISIT
    // =====================================================

    public async Task<VehicleVisitResponse?> GetVisitByIdAsync(
        Guid vehicleId,
        Guid vehicleVisitId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(vehicleId, "Vehicle ID");

        ValidateId(
            vehicleVisitId,
            "Vehicle visit ID");

        return await _vehicleRepository.GetVisitByIdAsync(
            vehicleId,
            vehicleVisitId,
            cancellationToken);
    }

    // =====================================================
    // RECORD NEW VEHICLE VISIT
    // =====================================================

    public async Task<VehicleVisitResponse?> AddVisitAsync(
        Guid vehicleId,
        CreateVehicleVisitRequest request,
        long? createdBy,
        CancellationToken cancellationToken = default)
    {
        ValidateId(vehicleId, "Vehicle ID");

        ArgumentNullException.ThrowIfNull(request);

        var odometer = ValidateOdometer(
            request.Odometer);

        var visitDate = ResolveVisitDate(
            request.VisitDate);

        var notes = NormalizeOptionalText(
            request.Notes,
            MaxNotesLength,
            "Service notes");

        var visit = new VehicleVisit
        {
            VehicleVisitId = Guid.NewGuid(),
            VehicleId = vehicleId,

            Odometer = odometer,
            VisitDate = visitDate,
            Notes = notes,

            CreatedAt = DateTime.UtcNow,
            CreatedBy = createdBy
        };

        return await _vehicleRepository.AddVisitAsync(
            vehicleId,
            visit,
            cancellationToken);
    }

    // =====================================================
    // CORRECT EXISTING VEHICLE VISIT
    // =====================================================

    public async Task<VehicleVisitResponse?> UpdateVisitAsync(
        Guid vehicleId,
        Guid vehicleVisitId,
        UpdateVehicleVisitRequest request,
        long? updatedBy,
        CancellationToken cancellationToken = default)
    {
        ValidateId(vehicleId, "Vehicle ID");

        ValidateId(
            vehicleVisitId,
            "Vehicle visit ID");

        ArgumentNullException.ThrowIfNull(request);

        var odometer = ValidateOdometer(
            request.Odometer);

        if (!request.VisitDate.HasValue)
        {
            throw new ArgumentException(
                "Visit date is required when updating a visit.");
        }

        var visitDate = ResolveVisitDate(
            request.VisitDate);

        var notes = NormalizeOptionalText(
            request.Notes,
            MaxNotesLength,
            "Service notes");

        return await _vehicleRepository.UpdateVisitAsync(
            vehicleId,
            vehicleVisitId,
            odometer,
            visitDate,
            notes,
            updatedBy,
            cancellationToken);
    }

    // =====================================================
    // DASHBOARD VEHICLE COUNT
    // =====================================================

    public async Task<VehicleCountResponse> GetVehicleCountAsync(
        CancellationToken cancellationToken = default)
    {
        return await _vehicleRepository.GetVehicleCountAsync(
            cancellationToken);
    }

    // =====================================================
    // REGISTRATION NUMBER NORMALIZATION
    // =====================================================

    private static string NormalizeRegistrationNumber(
        string? registrationNumber)
    {
        if (string.IsNullOrWhiteSpace(registrationNumber))
        {
            throw new ArgumentException(
                "Registration number is required.");
        }

        var trimmed = registrationNumber.Trim();

        if (trimmed.Length > MaxRegistrationLength)
        {
            throw new ArgumentException(
                $"Registration number cannot exceed " +
                $"{MaxRegistrationLength} characters.");
        }

        var normalized = new string(
            trimmed
                .Where(c =>
                    !char.IsWhiteSpace(c) &&
                    c != '-')
                .ToArray())
            .ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new ArgumentException(
                "Registration number is invalid.");
        }

        if (normalized.Length > MaxRegistrationLength)
        {
            throw new ArgumentException(
                $"Registration number cannot exceed " +
                $"{MaxRegistrationLength} characters.");
        }

        if (normalized.Any(c => !char.IsLetterOrDigit(c)))
        {
            throw new ArgumentException(
                "Registration number can contain only " +
                "letters, numbers, spaces and hyphens.");
        }

        return normalized;
    }

    // =====================================================
    // REQUIRED TEXT VALIDATION
    // =====================================================

    private static string NormalizeRequiredText(
        string? value,
        int maxLength,
        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                $"{fieldName} is required.");
        }

        var normalized = CollapseWhitespace(value);

        if (normalized.Length > maxLength)
        {
            throw new ArgumentException(
                $"{fieldName} cannot exceed " +
                $"{maxLength} characters.");
        }

        return normalized;
    }

    // =====================================================
    // OPTIONAL TEXT VALIDATION
    // =====================================================

    private static string? NormalizeOptionalText(
        string? value,
        int maxLength,
        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();

        if (normalized.Length > maxLength)
        {
            throw new ArgumentException(
                $"{fieldName} cannot exceed " +
                $"{maxLength} characters.");
        }

        return normalized;
    }

    // =====================================================
    // REMOVE UNNECESSARY WHITESPACE
    // =====================================================

    private static string CollapseWhitespace(string value)
    {
        return string.Join(
            " ",
            value.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries));
    }

    // =====================================================
    // MODEL / REGISTRATION YEAR VALIDATION
    // =====================================================

    private static int ValidateModelYear(int? model)
    {
        if (!model.HasValue)
        {
            throw new ArgumentException(
                "Model (registration year) is required.");
        }

        var currentYear = DateTime.UtcNow
            .AddHours(4)
            .Year;

        if (model.Value < MinModelYear ||
            model.Value > currentYear)
        {
            throw new ArgumentException(
                $"Model (registration year) must be between " +
                $"{MinModelYear} and {currentYear}.");
        }

        return model.Value;
    }


    // =====================================================
    // ODOMETER VALIDATION
    // =====================================================

    private static long ValidateOdometer(long? odometer)
    {
        if (!odometer.HasValue)
        {
            throw new ArgumentException(
                "Odometer reading is required.");
        }

        if (odometer.Value < 0)
        {
            throw new ArgumentException(
                "Odometer cannot be negative.");
        }

        return odometer.Value;
    }

    // =====================================================
    // VISIT DATE VALIDATION AND UTC CONVERSION
    // =====================================================

    private static DateTime ResolveVisitDate(
        DateTimeOffset? visitDate)
    {
        var now = DateTime.UtcNow;

        var utcDate = visitDate.HasValue
            ? visitDate.Value.UtcDateTime
            : now;

        if (utcDate == default)
        {
            throw new ArgumentException(
                "Visit date is invalid.");
        }

        if (utcDate > now)
        {
            throw new ArgumentException(
                "Visit date cannot be in the future.");
        }

        return utcDate;
    }

    // =====================================================
    // GUID VALIDATION
    // =====================================================

    private static void ValidateId(
        Guid id,
        string fieldName)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                $"{fieldName} is invalid.");
        }
    }

    // =====================================================
    // PAGINATION VALIDATION
    // =====================================================

    private static void ValidatePagination(
        int page,
        int pageSize)
    {
        if (page < 1)
        {
            throw new ArgumentException(
                "Page must be greater than zero.");
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            throw new ArgumentException(
                $"Page size must be between 1 " +
                $"and {MaxPageSize}.");
        }

        var skip = ((long)page - 1) * pageSize;

        if (skip > int.MaxValue)
        {
            throw new ArgumentException(
                "The requested page is outside " +
                "the supported range.");
        }
    }

    // =====================================================
    // DATE RANGE VALIDATION
    // =====================================================

    private static void ValidateDateRange(
        DateOnly? fromDate,
        DateOnly? toDate)
    {
        if (fromDate.HasValue &&
            toDate.HasValue &&
            fromDate.Value > toDate.Value)
        {
            throw new ArgumentException(
                "From date cannot be later than to date.");
        }

        if (fromDate == DateOnly.MinValue ||
            toDate == DateOnly.MinValue ||
            toDate == DateOnly.MaxValue)
        {
            throw new ArgumentException(
                "The requested date range is outside " +
                "the supported range.");
        }
    }
}