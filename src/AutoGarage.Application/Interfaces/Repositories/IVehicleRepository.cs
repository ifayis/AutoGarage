using AutoGarage.Application.Features.Vehicles;
using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IVehicleRepository
{
    // Vehicle queries

    Task<VehicleListResponse> GetAllAsync(
        VehicleQueryRequest request,
        CancellationToken cancellationToken = default);

    Task<VehicleResponse?> GetByIdAsync(
        Guid vehicleId,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<VehicleResponse?> GetByRegistrationNumberAsync(
        string registrationNumber,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default);

    Task<VehicleSuggestionsResponse> GetSuggestionsAsync(
        string? manufacturer = null,
        string? vehicleName = null,
        CancellationToken cancellationToken = default);

    // Vehicle commands

    Task<VehicleResponse> CreateAsync(
        Vehicle vehicle,
        VehicleVisit firstVisit,
        CancellationToken cancellationToken = default);

    Task<VehicleResponse?> UpdateAsync(
        Guid vehicleId,
        string registrationNumber,
        string manufacturer,
        string vehicleName,
        int model,
        bool isActive,
        long? updatedBy,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid vehicleId,
        long? deletedBy,
        CancellationToken cancellationToken = default);

    Task<VehicleResponse?> RestoreAsync(
        Guid vehicleId,
        long? restoredBy,
        CancellationToken cancellationToken = default);

    // Vehicle visit queries

    Task<VehicleVisitListResponse?> GetVisitsAsync(
        Guid vehicleId,
        VehicleVisitQueryRequest request,
        CancellationToken cancellationToken = default);

    Task<VehicleVisitResponse?> GetVisitByIdAsync(
        Guid vehicleId,
        Guid vehicleVisitId,
        CancellationToken cancellationToken = default);

    // Vehicle visit commands

    Task<VehicleVisitResponse?> AddVisitAsync(
        Guid vehicleId,
        VehicleVisit visit,
        CancellationToken cancellationToken = default);

    Task<VehicleVisitResponse?> UpdateVisitAsync(
        Guid vehicleId,
        Guid vehicleVisitId,
        long odometer,
        DateTime visitDate,
        string? notes,
        long? updatedBy,
        CancellationToken cancellationToken = default);

    // Dashboard statistics

    Task<VehicleCountResponse> GetVehicleCountAsync(
        CancellationToken cancellationToken = default);
}