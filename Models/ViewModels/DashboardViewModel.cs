using PermTransit.Models.Enums;

namespace PermTransit.Models.ViewModels;

/// <summary>
/// Данные для главной страницы (дашборда).
/// </summary>
public class DashboardViewModel
{
    public int TotalVehicles { get; set; }
    public int ActiveVehicles { get; set; }
    public int TotalDrivers { get; set; }
    public int ActiveDrivers { get; set; }
    public int TotalRoutes { get; set; }
    public int TotalCarriers { get; set; }

    public int TripsToday { get; set; }
    public int TripsInProgress { get; set; }
    public int TripsCompleted { get; set; }
    public int TripsCancelled { get; set; }
    public int TripsPlanned { get; set; }

    public decimal FuelCostLast30Days { get; set; }
    public decimal LitersLast30Days { get; set; }

    public List<RecentTripItem> RecentTrips { get; set; } = new();
    public List<TripsByDayPoint> TripsByDay { get; set; } = new();
    public Dictionary<TripStatus, int> TripsByStatus { get; set; } = new();
}

public class RecentTripItem
{
    public string TripNumber { get; set; } = "";
    public string RouteNumber { get; set; } = "";
    public string DriverName { get; set; } = "";
    public string VehiclePlate { get; set; } = "";
    public TripStatus Status { get; set; }
    public DateTime PlannedStartAt { get; set; }
}

public class TripsByDayPoint
{
    public DateTime Date { get; set; }
    public int Count { get; set; }
}
