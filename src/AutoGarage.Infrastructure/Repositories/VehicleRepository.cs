using System.Data;
using AutoGarage.Application.Features.Vehicles;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class VehicleRepository : IVehicleRepository
{
    private readonly AutoGarageDbContext _context;

    private static readonly TimeSpan OmanOffset =
        TimeSpan.FromHours(4);

    public VehicleRepository(AutoGarageDbContext context)
    {
        _context = context;
    }

    // =====================================================
    // VEHICLE QUERIES
    // =====================================================

    public async Task<VehicleListResponse> GetAllAsync(
        VehicleQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(request.Page, request.PageSize);

        var query = _context.Vehicles
            .AsNoTracking()
            .AsQueryable();

        if (!request.IncludeDeleted)
        {
            query = query.Where(x => !x.IsDeleted);
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(
                x => x.IsActive == request.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();

            var registrationSearch = new string(
                search
                    .Where(c =>
                        !char.IsWhiteSpace(c) &&
                        c != '-')
                    .ToArray())
                .ToUpperInvariant();

            var isModelSearch = int.TryParse(
                search,
                out var modelYear);

            if (!string.IsNullOrWhiteSpace(registrationSearch))
            {
                query = query.Where(x =>
                    x.RegistrationNumber.Contains(registrationSearch) ||
                    x.Manufacturer.Contains(search) ||
                    x.VehicleName.Contains(search) ||
                    (isModelSearch && x.Model == modelYear));
            }
            else
            {
                query = query.Where(x =>
                    x.Manufacturer.Contains(search) ||
                    x.VehicleName.Contains(search) ||
                    (isModelSearch && x.Model == modelYear));
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Manufacturer))
        {
            var manufacturer = request.Manufacturer.Trim();

            query = query.Where(
                x => x.Manufacturer == manufacturer);
        }

        if (!string.IsNullOrWhiteSpace(request.VehicleName))
        {
            var vehicleName = request.VehicleName.Trim();

            query = query.Where(
                x => x.VehicleName == vehicleName);
        }

        if (request.Model.HasValue)
        {
            var model = request.Model.Value;

            query = query.Where(x => x.Model == model);
        }

        ValidateDateRange(request.FromDate, request.ToDate);

        if (request.FromDate.HasValue)
        {
            var fromUtc =
                OmanDateToUtc(request.FromDate.Value);

            query = query.Where(
                x => x.LastVisitedAt >= fromUtc);
        }

        if (request.ToDate.HasValue)
        {
            var toUtc = OmanDateToUtc(
                request.ToDate.Value.AddDays(1));

            query = query.Where(
                x => x.LastVisitedAt < toUtc);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var skip = GetSkip(request.Page, request.PageSize);

        var items = await ProjectVehicles(
                query
                    .OrderByDescending(x => x.LastVisitedAt)
                    .ThenBy(x => x.VehicleId)
                    .Skip(skip)
                    .Take(request.PageSize))
            .ToListAsync(cancellationToken);

        foreach (var item in items)
        {
            FinalizeVehicleResponse(item);
        }

        return new VehicleListResponse
        {
            Items = items,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    public async Task<VehicleResponse?> GetByIdAsync(
        Guid vehicleId,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Vehicles
            .AsNoTracking()
            .Where(x => x.VehicleId == vehicleId);

        if (!includeDeleted)
        {
            query = query.Where(x => !x.IsDeleted);
        }

        var response = await ProjectVehicles(query)
            .SingleOrDefaultAsync(cancellationToken);

        if (response is not null)
        {
            FinalizeVehicleResponse(response);
        }

        return response;
    }

    public async Task<VehicleResponse?>
        GetByRegistrationNumberAsync(
            string registrationNumber,
            bool includeDeleted = false,
            CancellationToken cancellationToken = default)
    {
        var normalizedRegistration =
            NormalizeRegistrationNumber(registrationNumber);

        var query = _context.Vehicles
            .AsNoTracking()
            .Where(x =>
                x.RegistrationNumber == normalizedRegistration);

        if (!includeDeleted)
        {
            query = query.Where(x => !x.IsDeleted);
        }

        var response = await ProjectVehicles(query)
            .SingleOrDefaultAsync(cancellationToken);

        if (response is not null)
        {
            FinalizeVehicleResponse(response);
        }

        return response;
    }

    public async Task<VehicleSuggestionsResponse>
    GetSuggestionsAsync(
        string? manufacturer = null,
        string? vehicleName = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Vehicles
            .AsNoTracking()
            .Where(x => !x.IsDeleted);

        var manufacturers = await query
            .Select(x => x.Manufacturer)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var vehicleNameQuery = query;

        if (!string.IsNullOrWhiteSpace(manufacturer))
        {
            var value = manufacturer.Trim();

            vehicleNameQuery = vehicleNameQuery.Where(
                x => x.Manufacturer == value);
        }

        var vehicleNames = await vehicleNameQuery
            .Select(x => x.VehicleName)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var modelQuery = vehicleNameQuery;

        if (!string.IsNullOrWhiteSpace(vehicleName))
        {
            var value = vehicleName.Trim();

            modelQuery = modelQuery.Where(
                x => x.VehicleName == value);
        }

        var models = await modelQuery
            .Select(x => x.Model)
            .Distinct()
            .OrderByDescending(x => x)
            .ToListAsync(cancellationToken);

        return new VehicleSuggestionsResponse
        {
            Manufacturers = manufacturers,
            VehicleNames = vehicleNames,
            Models = models
        };
    }

    // =====================================================
    // CREATE VEHICLE AND FIRST VISIT
    // =====================================================

    public async Task<VehicleResponse> CreateAsync(
        Vehicle vehicle,
        VehicleVisit firstVisit,
        CancellationToken cancellationToken = default)
    {
        vehicle.RegistrationNumber =
            NormalizeRegistrationNumber(
                vehicle.RegistrationNumber);

        ValidateVisit(firstVisit.Odometer, firstVisit.VisitDate);

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            await EnsureRegistrationAvailableAsync(
                vehicle.RegistrationNumber,
                null,
                cancellationToken);

            if (vehicle.VehicleId == Guid.Empty)
            {
                vehicle.VehicleId = Guid.NewGuid();
            }

            if (firstVisit.VehicleVisitId == Guid.Empty)
            {
                firstVisit.VehicleVisitId = Guid.NewGuid();
            }

            var now = DateTime.UtcNow;

            vehicle.Odometer = firstVisit.Odometer;
            vehicle.LastVisitedAt = firstVisit.VisitDate;
            vehicle.IsActive = true;
            vehicle.IsDeleted = false;
            vehicle.CreatedAt = now;

            firstVisit.VehicleId = vehicle.VehicleId;
            firstVisit.Vehicle = vehicle;
            firstVisit.CreatedAt = now;

            vehicle.Visits.Add(firstVisit);

            _context.Vehicles.Add(vehicle);

            await SaveChangesAsync(cancellationToken);

            var response = await GetByIdAsync(
                vehicle.VehicleId,
                false,
                cancellationToken);

            if (response is null)
            {
                throw new InvalidOperationException(
                    "Unable to retrieve the created vehicle.");
            }

            await transaction.CommitAsync(cancellationToken);

            return response;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }

    // =====================================================
    // UPDATE VEHICLE
    // =====================================================

    public async Task<VehicleResponse?> UpdateAsync(
        Guid vehicleId,
        string registrationNumber,
        string manufacturer,
        string vehicleName,
        int model,
        bool isActive,
        long? updatedBy,
        CancellationToken cancellationToken = default)
    {
        registrationNumber =
            NormalizeRegistrationNumber(registrationNumber);

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var vehicle = await _context.Vehicles
                .SingleOrDefaultAsync(
                    x => x.VehicleId == vehicleId,
                    cancellationToken);

            if (vehicle is null)
            {
                return null;
            }

            if (vehicle.IsDeleted)
            {
                throw new InvalidOperationException(
                    "Restore the deleted vehicle before updating it.");
            }

            await EnsureRegistrationAvailableAsync(
                registrationNumber,
                vehicleId,
                cancellationToken);

            vehicle.RegistrationNumber = registrationNumber;
            vehicle.Manufacturer = manufacturer.Trim();
            vehicle.VehicleName = vehicleName.Trim();
            vehicle.Model = model;
            vehicle.IsActive = isActive;

            vehicle.UpdatedAt = DateTime.UtcNow;
            vehicle.UpdatedBy = updatedBy;

            await SaveChangesAsync(cancellationToken);

            var response = await GetByIdAsync(
                vehicleId,
                false,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return response;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }

    // =====================================================
    // SOFT DELETE VEHICLE
    // =====================================================

    public async Task<bool> DeleteAsync(
        Guid vehicleId,
        long? deletedBy,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var vehicle = await _context.Vehicles
                .SingleOrDefaultAsync(
                    x => x.VehicleId == vehicleId,
                    cancellationToken);

            if (vehicle is null)
            {
                return false;
            }

            if (vehicle.IsDeleted)
            {
                throw new InvalidOperationException(
                    "The vehicle is already deleted.");
            }

            var now = DateTime.UtcNow;

            vehicle.IsDeleted = true;
            vehicle.DeletedAt = now;
            vehicle.DeletedBy = deletedBy;

            vehicle.UpdatedAt = now;
            vehicle.UpdatedBy = deletedBy;

            await SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return true;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }

    // =====================================================
    // RESTORE VEHICLE
    // =====================================================

    public async Task<VehicleResponse?> RestoreAsync(
        Guid vehicleId,
        long? restoredBy,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var vehicle = await _context.Vehicles
                .SingleOrDefaultAsync(
                    x => x.VehicleId == vehicleId,
                    cancellationToken);

            if (vehicle is null)
            {
                return null;
            }

            if (!vehicle.IsDeleted)
            {
                throw new InvalidOperationException(
                    "The vehicle is not deleted.");
            }

            await EnsureRegistrationAvailableAsync(
                vehicle.RegistrationNumber,
                vehicleId,
                cancellationToken);

            vehicle.IsDeleted = false;
            vehicle.DeletedAt = null;
            vehicle.DeletedBy = null;

            vehicle.UpdatedAt = DateTime.UtcNow;
            vehicle.UpdatedBy = restoredBy;

            await SaveChangesAsync(cancellationToken);

            var response = await GetByIdAsync(
                vehicleId,
                false,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return response;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }

    // =====================================================
    // GET VEHICLE VISIT HISTORY
    // =====================================================

    public async Task<VehicleVisitListResponse?> GetVisitsAsync(
        Guid vehicleId,
        VehicleVisitQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(request.Page, request.PageSize);
        ValidateDateRange(request.FromDate, request.ToDate);

        var vehicle = await _context.Vehicles
            .AsNoTracking()
            .Where(x => x.VehicleId == vehicleId)
            .Select(x => new
            {
                x.VehicleId,
                x.RegistrationNumber
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (vehicle is null)
        {
            return null;
        }

        var query = _context.VehicleVisits
            .AsNoTracking()
            .Where(x => x.VehicleId == vehicleId);

        if (request.FromDate.HasValue)
        {
            var fromUtc =
                OmanDateToUtc(request.FromDate.Value);

            query = query.Where(x => x.VisitDate >= fromUtc);
        }

        if (request.ToDate.HasValue)
        {
            var toUtc = OmanDateToUtc(
                request.ToDate.Value.AddDays(1));

            query = query.Where(x => x.VisitDate < toUtc);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var skip = GetSkip(request.Page, request.PageSize);

        var items = await ProjectVisits(
                query
                    .OrderByDescending(x => x.VisitDate)
                    .ThenByDescending(x => x.VehicleVisitId)
                    .Skip(skip)
                    .Take(request.PageSize))
            .ToListAsync(cancellationToken);

        foreach (var item in items)
        {
            FinalizeVisitResponse(item);
        }

        return new VehicleVisitListResponse
        {
            VehicleId = vehicle.VehicleId,
            RegistrationNumber = vehicle.RegistrationNumber,
            Items = items,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    public async Task<VehicleVisitResponse?> GetVisitByIdAsync(
        Guid vehicleId,
        Guid vehicleVisitId,
        CancellationToken cancellationToken = default)
    {
        var query = _context.VehicleVisits
            .AsNoTracking()
            .Where(x =>
                x.VehicleId == vehicleId &&
                x.VehicleVisitId == vehicleVisitId);

        var response = await ProjectVisits(query)
            .SingleOrDefaultAsync(cancellationToken);

        if (response is not null)
        {
            FinalizeVisitResponse(response);
        }

        return response;
    }

    // =====================================================
    // ADD VEHICLE VISIT
    // =====================================================

    public async Task<VehicleVisitResponse?> AddVisitAsync(
        Guid vehicleId,
        VehicleVisit visit,
        CancellationToken cancellationToken = default)
    {
        ValidateVisit(visit.Odometer, visit.VisitDate);

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var vehicle = await _context.Vehicles
                .SingleOrDefaultAsync(
                    x => x.VehicleId == vehicleId,
                    cancellationToken);

            if (vehicle is null)
            {
                return null;
            }

            EnsureVehicleAvailableForVisit(vehicle);

            await ValidateVisitChronologyAsync(
                vehicleId,
                visit.VisitDate,
                visit.Odometer,
                null,
                cancellationToken);

            if (visit.VehicleVisitId == Guid.Empty)
            {
                visit.VehicleVisitId = Guid.NewGuid();
            }

            visit.VehicleId = vehicleId;
            visit.CreatedAt = DateTime.UtcNow;

            _context.VehicleVisits.Add(visit);

            await SaveChangesAsync(cancellationToken);

            await SynchronizeLatestVisitAsync(
                vehicle,
                visit.CreatedBy,
                cancellationToken);

            await SaveChangesAsync(cancellationToken);

            var response = await GetVisitByIdAsync(
                vehicleId,
                visit.VehicleVisitId,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return response;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }

    // =====================================================
    // UPDATE EXISTING VEHICLE VISIT
    // =====================================================

    public async Task<VehicleVisitResponse?> UpdateVisitAsync(
        Guid vehicleId,
        Guid vehicleVisitId,
        long odometer,
        DateTime visitDate,
        string? notes,
        long? updatedBy,
        CancellationToken cancellationToken = default)
    {
        ValidateVisit(odometer, visitDate);

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var vehicle = await _context.Vehicles
                .SingleOrDefaultAsync(
                    x => x.VehicleId == vehicleId,
                    cancellationToken);

            if (vehicle is null)
            {
                return null;
            }

            EnsureVehicleAvailableForVisit(vehicle);

            var visit = await _context.VehicleVisits
                .SingleOrDefaultAsync(
                    x => x.VehicleId == vehicleId &&
                         x.VehicleVisitId == vehicleVisitId,
                    cancellationToken);

            if (visit is null)
            {
                return null;
            }

            await ValidateVisitChronologyAsync(
                vehicleId,
                visitDate,
                odometer,
                vehicleVisitId,
                cancellationToken);

            visit.VisitDate = visitDate;
            visit.Odometer = odometer;
            visit.Notes = notes;

            visit.UpdatedAt = DateTime.UtcNow;
            visit.UpdatedBy = updatedBy;

            await SaveChangesAsync(cancellationToken);

            await SynchronizeLatestVisitAsync(
                vehicle,
                updatedBy,
                cancellationToken);

            await SaveChangesAsync(cancellationToken);

            var response = await GetVisitByIdAsync(
                vehicleId,
                vehicleVisitId,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return response;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }

    // =====================================================
    // DASHBOARD VEHICLE STATISTICS
    // =====================================================

    public async Task<VehicleCountResponse> GetVehicleCountAsync(
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var omanNow = nowUtc.Add(OmanOffset);

        var today = DateOnly.FromDateTime(omanNow);

        var monthStart = new DateOnly(
            omanNow.Year,
            omanNow.Month,
            1);

        var todayStartUtc = OmanDateToUtc(today);
        var tomorrowStartUtc =
            OmanDateToUtc(today.AddDays(1));

        var monthStartUtc = OmanDateToUtc(monthStart);
        var nextMonthStartUtc =
            OmanDateToUtc(monthStart.AddMonths(1));

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var vehicles = _context.Vehicles
            .AsNoTracking()
            .Where(x => !x.IsDeleted);

        var visits = _context.VehicleVisits
            .AsNoTracking()
            .Where(x => !x.Vehicle.IsDeleted);

        var todayVisits = visits.Where(x =>
            x.VisitDate >= todayStartUtc &&
            x.VisitDate < tomorrowStartUtc);

        var monthVisits = visits.Where(x =>
            x.VisitDate >= monthStartUtc &&
            x.VisitDate < nextMonthStartUtc);

        var totalVehicles = await vehicles.CountAsync(
            cancellationToken);

        var activeVehicles = await vehicles.CountAsync(
            x => x.IsActive,
            cancellationToken);

        var vehiclesVisitedToday = await todayVisits
            .Select(x => x.VehicleId)
            .Distinct()
            .CountAsync(cancellationToken);

        var vehiclesVisitedThisMonth = await monthVisits
            .Select(x => x.VehicleId)
            .Distinct()
            .CountAsync(cancellationToken);

        var newVehiclesToday = await vehicles.CountAsync(
            x => x.CreatedAt >= todayStartUtc &&
                 x.CreatedAt < tomorrowStartUtc,
            cancellationToken);

        var newVehiclesThisMonth = await vehicles.CountAsync(
            x => x.CreatedAt >= monthStartUtc &&
                 x.CreatedAt < nextMonthStartUtc,
            cancellationToken);

        var totalVisitsToday = await todayVisits.CountAsync(
            cancellationToken);

        var totalVisitsThisMonth = await monthVisits.CountAsync(
            cancellationToken);

        var totalVisits = await visits.CountAsync(
            cancellationToken);

        var response = new VehicleCountResponse
        {
            TotalVehicles = totalVehicles,
            ActiveVehicles = activeVehicles,
            InactiveVehicles = totalVehicles - activeVehicles,

            VehiclesVisitedToday = vehiclesVisitedToday,
            VehiclesVisitedThisMonth = vehiclesVisitedThisMonth,

            NewVehiclesToday = newVehiclesToday,
            NewVehiclesThisMonth = newVehiclesThisMonth,

            TotalVisitsToday = totalVisitsToday,
            TotalVisitsThisMonth = totalVisitsThisMonth,
            TotalVisits = totalVisits,

            AsOfDate = today,
            TimeZone = "Asia/Muscat"
        };

        await transaction.CommitAsync(cancellationToken);

        return response;
    }

    // =====================================================
    // VEHICLE PROJECTION
    // =====================================================

    private static IQueryable<VehicleResponse> ProjectVehicles(
        IQueryable<Vehicle> query)
    {
        return query.Select(x => new VehicleResponse
        {
            VehicleId = x.VehicleId,
            RegistrationNumber = x.RegistrationNumber,
            Manufacturer = x.Manufacturer,
            VehicleName = x.VehicleName,
            Model = x.Model,

            Odometer = x.Odometer,
            LastVisitedAt = x.LastVisitedAt,

            PreviousVisitedAt = x.Visits
                .OrderByDescending(v => v.VisitDate)
                .ThenByDescending(v => v.VehicleVisitId)
                .Skip(1)
                .Select(v => (DateTime?)v.VisitDate)
                .FirstOrDefault(),

            PreviousOdometer = x.Visits
                .OrderByDescending(v => v.VisitDate)
                .ThenByDescending(v => v.VehicleVisitId)
                .Skip(1)
                .Select(v => (long?)v.Odometer)
                .FirstOrDefault(),

            FirstVisitedAt = x.Visits
                .Select(v => (DateTime?)v.VisitDate)
                .Min() ?? x.LastVisitedAt,

            TotalVisits = x.Visits.Count(),

            LatestVisitNotes = x.Visits
                .OrderByDescending(v => v.VisitDate)
                .ThenByDescending(v => v.VehicleVisitId)
                .Select(v => v.Notes)
                .FirstOrDefault(),

            IsActive = x.IsActive,
            IsDeleted = x.IsDeleted,

            CreatedAt = x.CreatedAt,
            CreatedBy = x.CreatedBy,

            UpdatedAt = x.UpdatedAt,
            UpdatedBy = x.UpdatedBy,

            DeletedAt = x.DeletedAt,
            DeletedBy = x.DeletedBy
        });
    }

    // =====================================================
    // VISIT PROJECTION
    // =====================================================

    private IQueryable<VehicleVisitResponse> ProjectVisits(
        IQueryable<VehicleVisit> query)
    {
        return query.Select(x => new VehicleVisitResponse
        {
            VehicleVisitId = x.VehicleVisitId,
            VehicleId = x.VehicleId,

            VisitDate = x.VisitDate,
            Odometer = x.Odometer,

            PreviousOdometer = _context.VehicleVisits
                .Where(v =>
                    v.VehicleId == x.VehicleId &&
                    v.VisitDate < x.VisitDate)
                .OrderByDescending(v => v.VisitDate)
                .ThenByDescending(v => v.VehicleVisitId)
                .Select(v => (long?)v.Odometer)
                .FirstOrDefault(),

            Notes = x.Notes,

            CreatedAt = x.CreatedAt,
            CreatedBy = x.CreatedBy,

            UpdatedAt = x.UpdatedAt,
            UpdatedBy = x.UpdatedBy
        });
    }

    // =====================================================
    // REGISTRATION VALIDATION
    // =====================================================

    private async Task EnsureRegistrationAvailableAsync(
        string registrationNumber,
        Guid? excludedVehicleId,
        CancellationToken cancellationToken)
    {
        var query = _context.Vehicles
            .Where(x =>
                x.RegistrationNumber == registrationNumber);

        if (excludedVehicleId.HasValue)
        {
            query = query.Where(
                x => x.VehicleId != excludedVehicleId.Value);
        }

        var existing = await query
            .Select(x => new
            {
                x.VehicleId,
                x.IsDeleted
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is null)
        {
            return;
        }

        if (existing.IsDeleted)
        {
            throw new InvalidOperationException(
                "A deleted vehicle already exists with this " +
                "registration number. Restore the existing vehicle.");
        }

        throw new InvalidOperationException(
            "A vehicle already exists with this registration number.");
    }

    private static string NormalizeRegistrationNumber(
        string registrationNumber)
    {
        if (string.IsNullOrWhiteSpace(registrationNumber))
        {
            throw new ArgumentException(
                "Registration number is required.");
        }

        var normalized = new string(
            registrationNumber
                .Where(c => !char.IsWhiteSpace(c) && c != '-')
                .ToArray())
            .ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new ArgumentException(
                "Registration number is invalid.");
        }

        if (normalized.Length > 50)
        {
            throw new ArgumentException(
                "Registration number cannot exceed 50 characters.");
        }

        return normalized;
    }

    // =====================================================
    // CHRONOLOGICAL VISIT VALIDATION
    // =====================================================

    private async Task ValidateVisitChronologyAsync(
        Guid vehicleId,
        DateTime visitDate,
        long odometer,
        Guid? excludedVisitId,
        CancellationToken cancellationToken)
    {
        var query = _context.VehicleVisits
            .Where(x => x.VehicleId == vehicleId);

        if (excludedVisitId.HasValue)
        {
            query = query.Where(
                x => x.VehicleVisitId != excludedVisitId.Value);
        }

        var sameTimestampExists = await query.AnyAsync(
            x => x.VisitDate == visitDate,
            cancellationToken);

        if (sameTimestampExists)
        {
            throw new InvalidOperationException(
                "A visit already exists at this exact date and time.");
        }

        var previousVisit = await query
            .Where(x => x.VisitDate < visitDate)
            .OrderByDescending(x => x.VisitDate)
            .Select(x => new
            {
                x.VisitDate,
                x.Odometer
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (previousVisit is not null &&
            odometer < previousVisit.Odometer)
        {
            throw new InvalidOperationException(
                $"Odometer cannot be lower than the previous " +
                $"visit reading of {previousVisit.Odometer} km.");
        }

        var nextVisit = await query
            .Where(x => x.VisitDate > visitDate)
            .OrderBy(x => x.VisitDate)
            .Select(x => new
            {
                x.VisitDate,
                x.Odometer
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (nextVisit is not null &&
            odometer > nextVisit.Odometer)
        {
            throw new InvalidOperationException(
                $"Odometer cannot exceed the following " +
                $"visit reading of {nextVisit.Odometer} km.");
        }
    }

    // =====================================================
    // SYNCHRONIZE LATEST VEHICLE INFORMATION
    // =====================================================

    private async Task SynchronizeLatestVisitAsync(
        Vehicle vehicle,
        long? updatedBy,
        CancellationToken cancellationToken)
    {
        var latestVisit = await _context.VehicleVisits
            .AsNoTracking()
            .Where(x => x.VehicleId == vehicle.VehicleId)
            .OrderByDescending(x => x.VisitDate)
            .ThenByDescending(x => x.VehicleVisitId)
            .Select(x => new
            {
                x.VisitDate,
                x.Odometer
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (latestVisit is null)
        {
            throw new InvalidOperationException(
                "The vehicle does not have any visit history.");
        }

        vehicle.Odometer = latestVisit.Odometer;
        vehicle.LastVisitedAt = latestVisit.VisitDate;

        vehicle.UpdatedAt = DateTime.UtcNow;
        vehicle.UpdatedBy = updatedBy;
    }

    // =====================================================
    // COMMON VALIDATION
    // =====================================================

    private static void EnsureVehicleAvailableForVisit(
        Vehicle vehicle)
    {
        if (vehicle.IsDeleted)
        {
            throw new InvalidOperationException(
                "Restore the deleted vehicle before recording " +
                "or updating a visit.");
        }

        if (!vehicle.IsActive)
        {
            throw new InvalidOperationException(
                "Activate the vehicle before recording " +
                "or updating a visit.");
        }
    }

    private static void ValidateVisit(
        long odometer,
        DateTime visitDate)
    {
        if (odometer < 0)
        {
            throw new ArgumentException(
                "Odometer cannot be negative.");
        }

        if (visitDate == default)
        {
            throw new ArgumentException(
                "Visit date is required.");
        }

        if (visitDate.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Visit date must be converted to UTC.");
        }

        if (visitDate > DateTime.UtcNow)
        {
            throw new ArgumentException(
                "Visit date cannot be in the future.");
        }
    }

    private static void ValidatePagination(
        int page,
        int pageSize)
    {
        if (page < 1)
        {
            throw new ArgumentException(
                "Page must be greater than zero.");
        }

        if (pageSize < 1 || pageSize > 100)
        {
            throw new ArgumentException(
                "Page size must be between 1 and 100.");
        }

        GetSkip(page, pageSize);
    }

    private static int GetSkip(int page, int pageSize)
    {
        var skip = ((long)page - 1) * pageSize;

        if (skip > int.MaxValue || skip < 0)
        {
            throw new ArgumentException(
                "The requested page is outside the supported range.");
        }

        return (int)skip;
    }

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

    // =====================================================
    // DATE AND RESPONSE FORMATTING
    // =====================================================

    private static DateTime OmanDateToUtc(DateOnly date)
    {
        var localDate = date.ToDateTime(TimeOnly.MinValue);

        return new DateTimeOffset(
            localDate,
            OmanOffset).UtcDateTime;
    }

    private static DateTime AsUtc(DateTime value)
    {
        return DateTime.SpecifyKind(
            value,
            DateTimeKind.Utc);
    }

    private static DateTime? AsNullableUtc(DateTime? value)
    {
        return value.HasValue
            ? AsUtc(value.Value)
            : null;
    }

    private static void FinalizeVehicleResponse(
        VehicleResponse response)
    {
        response.LastVisitedAt =
            AsUtc(response.LastVisitedAt);

        response.FirstVisitedAt =
            AsUtc(response.FirstVisitedAt);

        response.PreviousVisitedAt =
            AsNullableUtc(response.PreviousVisitedAt);

        response.CreatedAt =
            AsUtc(response.CreatedAt);

        response.UpdatedAt =
            AsNullableUtc(response.UpdatedAt);

        response.DeletedAt =
            AsNullableUtc(response.DeletedAt);

        response.DistanceSincePreviousVisit =
            response.PreviousOdometer.HasValue
                ? response.Odometer -
                  response.PreviousOdometer.Value
                : null;
    }

    private static void FinalizeVisitResponse(
        VehicleVisitResponse response)
    {
        response.VisitDate =
            AsUtc(response.VisitDate);

        response.CreatedAt =
            AsUtc(response.CreatedAt);

        response.UpdatedAt =
            AsNullableUtc(response.UpdatedAt);

        response.DistanceSincePreviousVisit =
            response.PreviousOdometer.HasValue
                ? response.Odometer -
                  response.PreviousOdometer.Value
                : null;
    }

    // =====================================================
    // DATABASE ERROR HANDLING
    // =====================================================

    private async Task SaveChangesAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(
                cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sqlException &&
                  (sqlException.Number == 2601 ||
                   sqlException.Number == 2627))
        {
            throw new InvalidOperationException(
                "A duplicate vehicle or visit record was detected.",
                ex);
        }
    }
}