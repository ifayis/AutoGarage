using AutoGarage.Application.Features.Vehicles;

namespace AutoGarage.Application.Interfaces.Services;

public interface IVehicleService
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
        CreateVehicleRequest request,
        long? createdBy,
        CancellationToken cancellationToken = default);

    Task<VehicleResponse?> UpdateAsync(
        Guid vehicleId,
        UpdateVehicleRequest request,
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
        CreateVehicleVisitRequest request,
        long? createdBy,
        CancellationToken cancellationToken = default);

    Task<VehicleVisitResponse?> UpdateVisitAsync(
        Guid vehicleId,
        Guid vehicleVisitId,
        UpdateVehicleVisitRequest request,
        long? updatedBy,
        CancellationToken cancellationToken = default);

    // Dashboard statistics

    Task<VehicleCountResponse> GetVehicleCountAsync(
        CancellationToken cancellationToken = default);
}