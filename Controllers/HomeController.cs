using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models;
using PermTransit.Models.Enums;
using PermTransit.Models.ViewModels;

namespace PermTransit.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<HomeController> _logger;

    public HomeController(ApplicationDbContext db, ILogger<HomeController> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var today = DateTime.UtcNow.Date;
        var monthAgo = today.AddDays(-30);

        var vm = new DashboardViewModel
        {
            TotalVehicles = await _db.Vehicles.CountAsync(),
            ActiveVehicles = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Active),
            TotalDrivers = await _db.Drivers.CountAsync(),
            ActiveDrivers = await _db.Drivers.CountAsync(d => d.Status == DriverStatus.Active),
            TotalRoutes = await _db.Routes.CountAsync(r => r.IsActive),
            TotalCarriers = await _db.Carriers.CountAsync(),

            TripsToday = await _db.Trips.CountAsync(t => t.PlannedStartAt >= today && t.PlannedStartAt < today.AddDays(1)),
            TripsInProgress = await _db.Trips.CountAsync(t => t.Status == TripStatus.InProgress),
            TripsCompleted = await _db.Trips.CountAsync(t => t.Status == TripStatus.Completed),
            TripsCancelled = await _db.Trips.CountAsync(t => t.Status == TripStatus.Cancelled),
            TripsPlanned = await _db.Trips.CountAsync(t => t.Status == TripStatus.Planned),

            FuelCostLast30Days = await _db.Refuelings
                .Where(r => r.RefueledAt >= monthAgo)
                .SumAsync(r => (decimal?)r.TotalCost) ?? 0m,
            LitersLast30Days = await _db.Refuelings
                .Where(r => r.RefueledAt >= monthAgo)
                .SumAsync(r => (decimal?)r.Liters) ?? 0m
        };

        vm.RecentTrips = await _db.Trips
            .Include(t => t.Route)
            .Include(t => t.Driver)
            .Include(t => t.Vehicle)
            .OrderByDescending(t => t.PlannedStartAt)
            .Take(8)
            .Select(t => new RecentTripItem
            {
                TripNumber = t.TripNumber,
                RouteNumber = t.Route!.Number,
                DriverName = t.Driver!.FullName,
                VehiclePlate = t.Vehicle!.LicensePlate,
                Status = t.Status,
                PlannedStartAt = t.PlannedStartAt
            })
            .ToListAsync();

        // Группировка по дням за последние 14 дней
        var startDate = today.AddDays(-14);
        var tripsByDay = await _db.Trips
            .Where(t => t.PlannedStartAt >= startDate && t.PlannedStartAt < today.AddDays(1))
            .GroupBy(t => t.PlannedStartAt.Date)
            .Select(g => new TripsByDayPoint { Date = g.Key, Count = g.Count() })
            .ToListAsync();
        vm.TripsByDay = tripsByDay.OrderBy(p => p.Date).ToList();

        // Распределение по статусам
        var byStatus = await _db.Trips
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();
        vm.TripsByStatus = byStatus.ToDictionary(x => x.Status, x => x.Count);

        return View(vm);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
