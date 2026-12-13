namespace AutoGarage.Application.Features.Vehicles;

public sealed class VehicleCountResponse
{
    public int TotalVehicles { get; set; }

    public int ActiveVehicles { get; set; }

    public int InactiveVehicles { get; set; }

    public int VehiclesVisitedToday { get; set; }

    public int VehiclesVisitedThisMonth { get; set; }

    public int NewVehiclesToday { get; set; }

    public int NewVehiclesThisMonth { get; set; }

    public int TotalVisitsToday { get; set; }

    public int TotalVisitsThisMonth { get; set; }

    public int TotalVisits { get; set; }

    public DateOnly AsOfDate { get; set; }

    public string TimeZone { get; set; } = "Asia/Muscat";
}