using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;
using System.Globalization;
using Route = PermTransit.Models.Entities.Route;

namespace PermTransit.Controllers;

[Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Manager}")]
public class TripsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TripsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // GET: /Trips?status=...&routeId=...&driverId=...&from=...&to=...
    public async Task<IActionResult> Index(
    TripStatus? status, int? routeId, int? driverId,
    DateTime? from, DateTime? to,
    string sortBy = "PlannedStartAt", string sortOrder = "desc") // ← Новые параметры
    {
        var query = _db.Trips
            .Include(t => t.Route)
            .Include(t => t.Vehicle).ThenInclude(v => v!.Model).ThenInclude(m => m!.Brand)
            .Include(t => t.Driver)
            .AsNoTracking()
            .AsQueryable();

        // Фильтры
        if (status.HasValue) query = query.Where(t => t.Status == status.Value);
        if (routeId.HasValue) query = query.Where(t => t.RouteId == routeId.Value);
        if (driverId.HasValue) query = query.Where(t => t.DriverId == driverId.Value);
        if (from.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(from.Value, DateTimeKind.Utc);
            query = query.Where(t => t.PlannedStartAt >= fromUtc);
        }
        if (to.HasValue)
        {
            var toUtc = DateTime.SpecifyKind(to.Value, DateTimeKind.Utc);
            query = query.Where(t => t.PlannedStartAt <= toUtc);
        }

        // 🔧 Сортировка
        bool isDesc = sortOrder != "asc";
        switch (sortBy)
        {
            case "tripnumber":
                query = isDesc ? query.OrderByDescending(t => t.TripNumber) : query.OrderBy(t => t.TripNumber);
                break;
            case "route":
                query = isDesc ? query.OrderByDescending(t => t.Route!.Number) : query.OrderBy(t => t.Route!.Number);
                break;
            case "vehicle":
                query = isDesc ? query.OrderByDescending(t => t.Vehicle!.GarageNumber) : query.OrderBy(t => t.Vehicle!.GarageNumber);
                break;
            case "driver":
                query = isDesc ? query.OrderByDescending(t => t.Driver!.FullName) : query.OrderBy(t => t.Driver!.FullName);
                break;
            case "plannedstart":
                query = isDesc ? query.OrderByDescending(t => t.PlannedStartAt) : query.OrderBy(t => t.PlannedStartAt);
                break;
            case "status":
                query = isDesc ? query.OrderByDescending(t => t.Status) : query.OrderBy(t => t.Status);
                break;
            default:
                query = isDesc ? query.OrderByDescending(t => t.PlannedStartAt) : query.OrderBy(t => t.PlannedStartAt);
                break;
        }

        var trips = await query
            .Take(300)
            .ToListAsync();

        // Сохраняем параметры сортировки и фильтров для View
        ViewBag.SortBy = sortBy;
        ViewBag.SortOrder = sortOrder;
        ViewBag.Status = status;
        ViewBag.RouteId = routeId;
        ViewBag.DriverId = driverId;
        ViewBag.From = from?.ToString("yyyy-MM-ddTHH:mm");
        ViewBag.To = to?.ToString("yyyy-MM-ddTHH:mm");

        ViewBag.Routes = new SelectList(
            await _db.Routes.OrderBy(r => r.Number).Select(r => new { r.Id, Title = "№" + r.Number + " " + r.Name }).ToListAsync(),
            "Id", "Title", routeId);
        ViewBag.Drivers = new SelectList(
            await _db.Drivers.OrderBy(d => d.FullName).ToListAsync(),
            "Id", "FullName", driverId);

        return View(trips);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var trip = await _db.Trips
            .Include(t => t.Route).ThenInclude(r => r!.Carrier)
            .Include(t => t.Route).ThenInclude(r => r!.Stops)
            .Include(t => t.Vehicle).ThenInclude(v => v!.Model).ThenInclude(m => m!.Brand)
            .Include(t => t.Driver)
            .Include(t => t.CreatedBy)
            .Include(t => t.Refuelings)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);
        if (trip == null) return NotFound();
        return View(trip);
    }

    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher}")]
    public async Task<IActionResult> Create()
    {
        await LoadSelectListsAsync();
        var trip = new Trip
        {
            PlannedStartAt = DateTime.Now.Date.AddHours(8),
            PlannedEndAt = DateTime.Now.Date.AddHours(9),
            TripNumber = "T-" + DateTime.Now.ToString("yyyyMMdd-HHmm")
        };
        return View(trip);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher}")]
    public async Task<IActionResult> Create(
    [Bind("RouteId,VehicleId,DriverId,PlannedStartAt,PlannedEndAt,ActualStartAt,ActualEndAt,Status,Notes,TripNumber")] Trip trip,
    string? Distance) // Принимаем как строку
    {
        if (!string.IsNullOrWhiteSpace(trip.TripNumber))
        {
            var exists = await _db.Trips.AnyAsync(t => t.TripNumber == trip.TripNumber);
            if (exists)
            {
                ModelState.AddModelError(nameof(Trip.TripNumber), $"Рейс '{trip.TripNumber}' уже существует.");
            }
        }

        // Ручная конвертация запятой в точку для Distance
        if (!string.IsNullOrWhiteSpace(Distance))
        {
            var normalized = Distance.Trim().Replace(',', '.');

            // Проверка длины строки ДО парсинга
            if (normalized.Length > 15)
            {
                ModelState.AddModelError("Distance", "Расстояние не может быть таким большим (макс. 1000 км)");
            }
            // Используем TryParse вместо Convert — не выбрасывает исключения
            else if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedDistance))
            {
                trip.Distance = parsedDistance;

                // Валидация диапазона
                if (trip.Distance < 0)
                    ModelState.AddModelError("Distance", "Пробег не может быть отрицательным");
                else if (trip.Distance > 1000)
                    ModelState.AddModelError("Distance", "Пробег не может превышать 1000 км");
            }
            else
            {
                ModelState.AddModelError("Distance", "Неверный формат числа");
            }
        }

        if (trip.PlannedEndAt <= trip.PlannedStartAt)
            ModelState.AddModelError(nameof(Trip.PlannedEndAt), "Окончание должно быть позже начала.");

        // Если есть ошибки — возвращаем форму
        if (!ModelState.IsValid)
        {
            await LoadSelectListsAsync(trip.RouteId, trip.VehicleId, trip.DriverId);
            return View(trip);
        }

        // Сохранение с обработкой ошибок БД
        try
        {
            trip.PlannedStartAt = TimeZoneInfo.ConvertTimeToUtc(trip.PlannedStartAt);
            trip.PlannedEndAt = TimeZoneInfo.ConvertTimeToUtc(trip.PlannedEndAt);

            if (trip.ActualStartAt.HasValue)
                trip.ActualStartAt = TimeZoneInfo.ConvertTimeToUtc(trip.ActualStartAt.Value);
            if (trip.ActualEndAt.HasValue)
                trip.ActualEndAt = TimeZoneInfo.ConvertTimeToUtc(trip.ActualEndAt.Value);

            trip.CreatedByUserId = _userManager.GetUserId(User);
            trip.CreatedAt = DateTime.UtcNow;

            _db.Add(trip);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Рейс {trip.TripNumber} создан.";
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("IX_Trips_TripNumber") == true)
        {
            // 🔧 Ловим дубликат номера рейса на уровне БД
            ModelState.AddModelError(nameof(Trip.TripNumber), "Рейс с таким номером уже существует.");
            await LoadSelectListsAsync(trip.RouteId, trip.VehicleId, trip.DriverId);
            return View(trip);
        }
        catch (Exception)
        {
            ModelState.AddModelError("", "Ошибка при сохранении рейса.");
            await LoadSelectListsAsync(trip.RouteId, trip.VehicleId, trip.DriverId);
            return View(trip);
        }
    }

    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher}")]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var trip = await _db.Trips.FindAsync(id);
        if (trip == null) return NotFound();
        await LoadSelectListsAsync(trip.RouteId, trip.VehicleId, trip.DriverId);
        return View(trip);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher}")]
    public async Task<IActionResult> Edit(
    int id,
    [Bind("RouteId,VehicleId,DriverId,PlannedStartAt,PlannedEndAt,ActualStartAt,ActualEndAt,Status,Notes,TripNumber")] Trip trip,
    string? Distance) // Принимаем как строку
    {
        if (id != trip.Id) return NotFound();
        if (trip.PlannedEndAt <= trip.PlannedStartAt)
            ModelState.AddModelError(nameof(Trip.PlannedEndAt), "Окончание должно быть позже начала.");

        // Ручная конвертация
        if (!string.IsNullOrWhiteSpace(Distance))
        {
            var normalized = Distance.Trim().Replace(',', '.');

            if (normalized.Length > 15)
            {
                ModelState.AddModelError("Distance", "Расстояние не может быть таким большим (макс. 1000 км)");
            }
            else if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedDistance))
            {
                trip.Distance = parsedDistance;

                if (trip.Distance < 0)
                    ModelState.AddModelError("Distance", "Пробег не может быть отрицательным");
                else if (trip.Distance > 1000)
                    ModelState.AddModelError("Distance", "Пробег не может превышать 1000 км");
            }
            else
            {
                ModelState.AddModelError("Distance", "Неверный формат числа");
            }
        }

        trip.PlannedStartAt = TimeZoneInfo.ConvertTimeToUtc(trip.PlannedStartAt);
        trip.PlannedEndAt = TimeZoneInfo.ConvertTimeToUtc(trip.PlannedEndAt);

        if (trip.ActualStartAt.HasValue)
            trip.ActualStartAt = TimeZoneInfo.ConvertTimeToUtc(trip.ActualStartAt.Value);
        if (trip.ActualEndAt.HasValue)
            trip.ActualEndAt = TimeZoneInfo.ConvertTimeToUtc(trip.ActualEndAt.Value);

        if (ModelState.IsValid)
        {
            var existing = await _db.Trips.FindAsync(id);
            if (existing == null) return NotFound();

            existing.TripNumber = trip.TripNumber;
            existing.RouteId = trip.RouteId;
            existing.VehicleId = trip.VehicleId;
            existing.DriverId = trip.DriverId;
            existing.PlannedStartAt = trip.PlannedStartAt;
            existing.PlannedEndAt = trip.PlannedEndAt;
            existing.ActualStartAt = trip.ActualStartAt;
            existing.ActualEndAt = trip.ActualEndAt;
            existing.Status = trip.Status;
            existing.Distance = trip.Distance; // ← Теперь сюда попадёт правильное значение
            existing.Notes = trip.Notes;
            existing.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
            TempData["Success"] = $"Рейс {existing.TripNumber} обновлён.";
            return RedirectToAction(nameof(Index));
        }
        await LoadSelectListsAsync(trip.RouteId, trip.VehicleId, trip.DriverId);
        return View(trip);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var trip = await _db.Trips
            .Include(t => t.Route)
            .Include(t => t.Vehicle)
            .Include(t => t.Driver)
            .Include(t => t.Refuelings)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);
        if (trip == null) return NotFound();
        return View(trip);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var trip = await _db.Trips.Include(t => t.Refuelings).FirstOrDefaultAsync(t => t.Id == id);
        if (trip == null) return NotFound();
        if (trip.Refuelings.Any())
        {
            TempData["Error"] = $"Нельзя удалить рейс: есть {trip.Refuelings.Count} заправок.";
            return RedirectToAction(nameof(Index));
        }
        _db.Remove(trip);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Рейс удалён.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Trips/Start/5
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Driver}")]
    public async Task<IActionResult> Start(int id)
    {
        var trip = await _db.Trips.FindAsync(id);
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
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Trips/Finish/5
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Driver}")]
    public async Task<IActionResult> Finish(int id, string? distance) // 🔑 Принимаем как string
    {
        var trip = await _db.Trips.Include(t => t.Route).FirstOrDefaultAsync(t => t.Id == id);
        if (trip == null) return NotFound();
        if (trip.Status != TripStatus.InProgress)
        {
            TempData["Error"] = "Завершить можно только рейс в процессе.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // 🔧 Ручная конвертация запятой в точку
        if (!string.IsNullOrWhiteSpace(distance))
        {
            var normalized = distance.Trim().Replace(',', '.');

            if (normalized.Length > 15)
            {
                ModelState.AddModelError("distance", "Пробег не может быть таким большим (макс. 1000 км)");
            }
            else if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedDistance))
            {
                trip.Distance = parsedDistance;

                if (trip.Distance < 0)
                    ModelState.AddModelError("distance", "Пробег не может быть отрицательным");
                else if (trip.Distance > 1000)
                    ModelState.AddModelError("distance", "Пробег не может превышать 1000 км");
            }
            else
            {
                ModelState.AddModelError("distance", "Неверный формат числа");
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
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Trips/Cancel/5
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher}")]
    public async Task<IActionResult> Cancel(int id, string? reason)
    {
        var trip = await _db.Trips.FindAsync(id);
        if (trip == null) return NotFound();
        if (trip.Status == TripStatus.Completed)
        {
            TempData["Error"] = "Нельзя отменить уже завершённый рейс.";
            return RedirectToAction(nameof(Details), new { id });
        }
        trip.Status = TripStatus.Cancelled;
        trip.Notes = string.IsNullOrWhiteSpace(reason) ? trip.Notes : $"[Отмена] {reason}\n{trip.Notes}".Trim();
        trip.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Рейс {trip.TripNumber} отменён.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task LoadSelectListsAsync(int? routeId = null, int? vehicleId = null, int? driverId = null)
    {
        ViewBag.RouteId = new SelectList(
            await _db.Routes.Where(r => r.IsActive).OrderBy(r => r.Number)
                .Select(r => new { r.Id, Title = "№" + r.Number + " " + r.Name }).ToListAsync(),
            "Id", "Title", routeId);

        ViewBag.VehicleId = new SelectList(
            await _db.Vehicles.Include(v => v.Model).ThenInclude(m => m!.Brand)
                .Where(v => v.Status == VehicleStatus.Active).OrderBy(v => v.GarageNumber)
                .Select(v => new { v.Id, Title = v.GarageNumber + " · " + v.LicensePlate }).ToListAsync(),
            "Id", "Title", vehicleId);

        ViewBag.DriverId = new SelectList(
            await _db.Drivers.Where(d => d.Status == DriverStatus.Active)
                .OrderBy(d => d.FullName).ToListAsync(),
            "Id", "FullName", driverId);
    }
}
