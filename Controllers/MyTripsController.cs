using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;
using System.Globalization;

namespace PermTransit.Controllers;

/// <summary>
/// Личный кабинет водителя: его рейсы и возможность отметить старт/финиш.
/// </summary>
[Authorize(Roles = UserRoles.Driver)]
public class MyTripsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public MyTripsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    private async Task<Driver?> GetCurrentDriverAsync()
    {
        var userId = _userManager.GetUserId(User);
        return await _db.Drivers
            .Include(d => d.Carrier)
            .FirstOrDefaultAsync(d => d.UserId == userId);
    }

    public async Task<IActionResult> Index()
    {
        var driver = await GetCurrentDriverAsync();
        if (driver == null)
        {
            TempData["Error"] = "Ваш пользователь не связан с профилем водителя.";
            return RedirectToAction("Index", "Home");
        }

        var todayLocal = DateTime.Today;
        var fromUtc = DateTime.SpecifyKind(todayLocal.AddDays(-1), DateTimeKind.Utc);
        var toUtc = DateTime.SpecifyKind(todayLocal.AddDays(7), DateTimeKind.Utc);

        var trips = await _db.Trips
            .Where(t => t.DriverId == driver.Id && t.PlannedStartAt >= fromUtc && t.PlannedStartAt <= toUtc)
            .Include(t => t.Route)
            .Include(t => t.Vehicle).ThenInclude(v => v!.Model).ThenInclude(m => m!.Brand)
            .OrderBy(t => t.PlannedStartAt)
            .AsNoTracking()
            .ToListAsync();

        ViewBag.Driver = driver;
        ViewBag.TodayCount = trips.Count(t => t.PlannedStartAt.Date == todayLocal);
        ViewBag.InProgressCount = trips.Count(t => t.Status == TripStatus.InProgress);
        ViewBag.DoneCount = trips.Count(t => t.Status == TripStatus.Completed);
        return View(trips);
    }

    public async Task<IActionResult> History()
    {
        var driver = await GetCurrentDriverAsync();
        if (driver == null) return RedirectToAction(nameof(Index));

        var trips = await _db.Trips
            .Where(t => t.DriverId == driver.Id)
            .Include(t => t.Route)
            .Include(t => t.Vehicle)
            .OrderByDescending(t => t.PlannedStartAt)
            .Take(200)
            .AsNoTracking()
            .ToListAsync();

        ViewBag.Driver = driver;
        return View(trips);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var driver = await GetCurrentDriverAsync();
        if (driver == null) return NotFound();

        var trip = await _db.Trips
            .Include(t => t.Route).ThenInclude(r => r!.Carrier)
            .Include(t => t.Route).ThenInclude(r => r!.Stops)
            .Include(t => t.Vehicle).ThenInclude(v => v!.Model).ThenInclude(m => m!.Brand)
            .Include(t => t.Driver)
            .Include(t => t.Refuelings)
            .FirstOrDefaultAsync(t => t.Id == id && t.DriverId == driver.Id);

        if (trip == null) return NotFound();
        return View(trip);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id)
    {
        var driver = await GetCurrentDriverAsync();
        if (driver == null) return NotFound();

        var trip = await _db.Trips
            .FirstOrDefaultAsync(t => t.Id == id && t.DriverId == driver.Id);

        if (trip == null) return NotFound();
        if (trip.Status != TripStatus.Planned)
        {
            TempData["Error"] = "Стартовать можно только запланированный рейс.";
            return RedirectToAction(nameof(Details), new { id });
        }

        trip.Status = TripStatus.InProgress;
        trip.ActualStartAt = DateTime.UtcNow;
        trip.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Рейс {trip.TripNumber} стартовал.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Finish(int id, string? distance)
    {
        var driver = await GetCurrentDriverAsync();
        if (driver == null) return NotFound();

        var trip = await _db.Trips
            .Include(t => t.Route)
            .FirstOrDefaultAsync(t => t.Id == id && t.DriverId == driver.Id);

        if (trip == null) return NotFound();
        if (trip.Status != TripStatus.InProgress)
        {
            TempData["Error"] = "Завершить можно только рейс в процессе.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Обработка расстояния
        if (!string.IsNullOrWhiteSpace(distance))
        {
            var normalized = distance.Trim().Replace(',', '.');
            if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedDistance))
            {
                trip.Distance = parsedDistance;
            }
            else
            {
                trip.Distance = trip.Route?.LengthKm ?? 0;
            }
        }
        else
        {
            trip.Distance = trip.Route?.LengthKm ?? 0;
        }

        trip.Status = TripStatus.Completed;
        trip.ActualEndAt = DateTime.UtcNow;
        trip.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Рейс {trip.TripNumber} завершён.";
        return RedirectToAction(nameof(Index));
    }
}
