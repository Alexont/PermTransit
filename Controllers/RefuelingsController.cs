using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;
using System.Globalization;

namespace PermTransit.Controllers;

[Authorize]
public class RefuelingsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public RefuelingsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // GET: /Refuelings
    // Driver sees only his own refuelings, everyone else — all.
    public async Task<IActionResult> Index(
    int? vehicleId, int? driverId, DateTime? from, DateTime? to,
    string sortBy = "RefueledAt", string sortOrder = "desc")
    {
        var query = _db.Refuelings
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.Trip)
            .AsNoTracking()
            .AsQueryable();

        if (User.IsInRole(UserRoles.Driver) && !User.IsInRole(UserRoles.Administrator))
        {
            var userId = _userManager.GetUserId(User);
            query = query.Where(r => r.Driver != null && r.Driver.UserId == userId);
        }

        if (vehicleId.HasValue) query = query.Where(r => r.VehicleId == vehicleId.Value);
        if (driverId.HasValue) query = query.Where(r => r.DriverId == driverId.Value);
        if (from.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(from.Value, DateTimeKind.Utc);
            query = query.Where(r => r.RefueledAt >= fromUtc);
        }
        if (to.HasValue)
        {
            var toUtc = DateTime.SpecifyKind(to.Value, DateTimeKind.Utc);
            query = query.Where(r => r.RefueledAt <= toUtc);
        }

        // 🔧 Сортировка
        bool isDesc = sortOrder != "asc";
        switch (sortBy.ToLower())
        {
            case "refueledat":
                query = isDesc ? query.OrderByDescending(r => r.RefueledAt) : query.OrderBy(r => r.RefueledAt);
                break;
            case "station":
                query = isDesc ? query.OrderByDescending(r => r.StationName) : query.OrderBy(r => r.StationName);
                break;
            case "vehicle":
                query = isDesc ? query.OrderByDescending(r => r.Vehicle!.GarageNumber) : query.OrderBy(r => r.Vehicle!.GarageNumber);
                break;
            case "driver":
                query = isDesc ? query.OrderByDescending(r => r.Driver!.FullName) : query.OrderBy(r => r.Driver!.FullName);
                break;
            case "liters":
                query = isDesc ? query.OrderByDescending(r => r.Liters) : query.OrderBy(r => r.Liters);
                break;
            case "priceperliter":
                query = isDesc ? query.OrderByDescending(r => r.PricePerLiter) : query.OrderBy(r => r.PricePerLiter);
                break;
            case "totalcost":
                query = isDesc ? query.OrderByDescending(r => r.TotalCost) : query.OrderBy(r => r.TotalCost);
                break;
            default:
                query = isDesc ? query.OrderByDescending(r => r.RefueledAt) : query.OrderBy(r => r.RefueledAt);
                break;
        }

        var list = await query.Take(300).ToListAsync();

        ViewBag.SortBy = sortBy;
        ViewBag.SortOrder = sortOrder;
        ViewBag.VehicleId = vehicleId;
        ViewBag.DriverId = driverId;
        ViewBag.From = from?.ToString("yyyy-MM-ddTHH:mm");
        ViewBag.To = to?.ToString("yyyy-MM-ddTHH:mm");

        ViewBag.Vehicles = new SelectList(
            await _db.Vehicles.OrderBy(v => v.GarageNumber)
                .Select(v => new { v.Id, Title = v.GarageNumber + " · " + v.LicensePlate }).ToListAsync(),
            "Id", "Title", vehicleId);
        ViewBag.Drivers = new SelectList(
            await _db.Drivers.OrderBy(d => d.FullName).ToListAsync(),
            "Id", "FullName", driverId);

        ViewBag.TotalLiters = list.Sum(r => r.Liters);
        ViewBag.TotalCost = list.Sum(r => r.TotalCost);

        return View(list);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var r = await _db.Refuelings
            .Include(x => x.Vehicle).ThenInclude(v => v!.Model).ThenInclude(m => m!.Brand)
            .Include(x => x.Driver)
            .Include(x => x.Trip).ThenInclude(t => t!.Route)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();

        // Driver can only see his own
        if (User.IsInRole(UserRoles.Driver) && !User.IsInRole(UserRoles.Administrator))
        {
            var userId = _userManager.GetUserId(User);
            if (r.Driver?.UserId != userId) return Forbid();
        }
        return View(r);
    }

    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Driver}")]
    public async Task<IActionResult> Create(int? tripId)
    {
        await LoadSelectListsAsync(tripId: tripId);
        var r = new Refueling
        {
            RefueledAt = DateTime.Now,
            TripId = tripId
        };

        // If current user is a driver — prefill their own id
        if (User.IsInRole(UserRoles.Driver))
        {
            var userId = _userManager.GetUserId(User);
            var driver = await _db.Drivers.FirstOrDefaultAsync(d => d.UserId == userId);
            if (driver != null) r.DriverId = driver.Id;
        }

        return View(r);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Driver}")]
    public async Task<IActionResult> Create([Bind("VehicleId,DriverId,TripId,StationName,RefueledAt,OdometerKm")] Refueling refueling,
    string? Liters, string? PricePerLiter, string? TotalCost)
    {
        if (!string.IsNullOrWhiteSpace(Liters))
        {
            if (decimal.TryParse(Liters.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedLiters))
            {
                refueling.Liters = parsedLiters;

                // Проверка на отрицательное значение
                if (refueling.Liters <= 0)
                    ModelState.AddModelError("Liters", "Литры должны быть больше 0");
                else if (refueling.Liters > 1000)
                    ModelState.AddModelError("Liters", "Литры не могут превышать 1000");
            }
            else
            {
                ModelState.AddModelError("Liters", "Неверный формат числа");
            }
        }
        else
        {
            ModelState.AddModelError("Liters", "Поле обязательно для заполнения");
        }

        if (!string.IsNullOrWhiteSpace(PricePerLiter))
        {
            if (decimal.TryParse(PricePerLiter.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedPrice))
            {
                refueling.PricePerLiter = parsedPrice;

                // Проверка диапазона
                if (refueling.PricePerLiter <= 0)
                    ModelState.AddModelError("PricePerLiter", "Цена должна быть больше 0");
                else if (refueling.PricePerLiter > 1000)
                    ModelState.AddModelError("PricePerLiter", "Цена за литр не может превышать 1000 ₽");
            }
            else
            {
                ModelState.AddModelError("PricePerLiter", "Неверный формат числа");
            }
        }
        else
        {
            ModelState.AddModelError("PricePerLiter", "Поле обязательно для заполнения");
        }

        if (!string.IsNullOrWhiteSpace(TotalCost))
        {
            if (decimal.TryParse(TotalCost.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedTotal))
            {
                refueling.TotalCost = parsedTotal;

                if (refueling.TotalCost < 0)
                    ModelState.AddModelError("TotalCost", "Стоимость не может быть отрицательной");
                else if (refueling.TotalCost > 10_000_000)
                    ModelState.AddModelError("TotalCost", "Стоимость не может превышать 10 000 000 ₽");
            }
            else
            {
                ModelState.AddModelError("TotalCost", "Неверный формат числа");
            }
        }
        else
        {
            refueling.TotalCost = 0;
        }

        refueling.RefueledAt = DateTime.SpecifyKind(refueling.RefueledAt, DateTimeKind.Utc);

        // Авто-расчёт итога, если не указан
        if (refueling.TotalCost == 0 && refueling.Liters > 0 && refueling.PricePerLiter > 0)
            refueling.TotalCost = Math.Round(refueling.Liters * refueling.PricePerLiter, 2);

        // Driver не может создать за другого
        if (User.IsInRole(UserRoles.Driver) && !User.IsInRole(UserRoles.Administrator))
        {
            var userId = _userManager.GetUserId(User);
            var ownDriverId = await _db.Drivers.Where(d => d.UserId == userId).Select(d => (int?)d.Id).FirstOrDefaultAsync();
            if (ownDriverId.HasValue)
                refueling.DriverId = ownDriverId.Value;
        }

        if (ModelState.IsValid)
        {
            _db.Add(refueling);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Заправка на {refueling.Liters} л добавлена.";
            return RedirectToAction(nameof(Index));
        }

        await LoadSelectListsAsync(refueling.VehicleId, refueling.DriverId, refueling.TripId);
        return View(refueling);
    }

    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher}")]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var r = await _db.Refuelings.FindAsync(id);
        if (r == null) return NotFound();
        await LoadSelectListsAsync(r.VehicleId, r.DriverId, r.TripId);
        return View(r);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher}")]
    public async Task<IActionResult> Edit(
    int id,
    [Bind("Id,VehicleId,DriverId,TripId,StationName,RefueledAt,OdometerKm")] Refueling refueling,
    string Liters, string PricePerLiter, string TotalCost)
    {
        if (id != refueling.Id) return NotFound();

        if (!string.IsNullOrWhiteSpace(Liters))
        {
            if (decimal.TryParse(Liters.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedLiters))
            {
                refueling.Liters = parsedLiters;

                if (refueling.Liters <= 0)
                    ModelState.AddModelError("Liters", "Литры должны быть больше 0");
                else if (refueling.Liters > 1000)
                    ModelState.AddModelError("Liters", "Литры не могут превышать 1000");
            }
            else
            {
                ModelState.AddModelError("Liters", "Неверный формат числа");
            }
        }
        else
        {
            ModelState.AddModelError("Liters", "Поле обязательно для заполнения");
        }

        if (!string.IsNullOrWhiteSpace(PricePerLiter))
        {
            if (decimal.TryParse(PricePerLiter.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedPrice))
            {
                refueling.PricePerLiter = parsedPrice;

                if (refueling.PricePerLiter <= 0)
                    ModelState.AddModelError("PricePerLiter", "Цена должна быть больше 0");
                else if (refueling.PricePerLiter > 1000)
                    ModelState.AddModelError("PricePerLiter", "Цена за литр не может превышать 1000 ₽");
            }
            else
            {
                ModelState.AddModelError("PricePerLiter", "Неверный формат числа");
            }
        }
        else
        {
            ModelState.AddModelError("PricePerLiter", "Поле обязательно для заполнения");
        }

        if (!string.IsNullOrWhiteSpace(TotalCost))
        {
            if (decimal.TryParse(TotalCost.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedTotal))
            {
                refueling.TotalCost = parsedTotal;

                if (refueling.TotalCost < 0)
                    ModelState.AddModelError("TotalCost", "Стоимость не может быть отрицательной");
                else if (refueling.TotalCost > 10_000_000)
                    ModelState.AddModelError("TotalCost", "Стоимость не может превышать 10 000 000 ₽");
            }
            else
            {
                ModelState.AddModelError("TotalCost", "Неверный формат числа");
            }
        }
        else
        {
            refueling.TotalCost = 0;
        }

        refueling.RefueledAt = DateTime.SpecifyKind(refueling.RefueledAt, DateTimeKind.Utc);

        if (refueling.TotalCost == 0 && refueling.Liters > 0 && refueling.PricePerLiter > 0)
            refueling.TotalCost = Math.Round(refueling.Liters * refueling.PricePerLiter, 2);

        if (ModelState.IsValid)
        {
            _db.Update(refueling);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Заправка обновлена.";
            return RedirectToAction(nameof(Index));
        }

        await LoadSelectListsAsync(refueling.VehicleId, refueling.DriverId, refueling.TripId);
        return View(refueling);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var r = await _db.Refuelings
            .Include(x => x.Vehicle)
            .Include(x => x.Driver)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        return View(r);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var r = await _db.Refuelings.FindAsync(id);
        if (r == null) return NotFound();
        _db.Remove(r);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Заправка удалена.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadSelectListsAsync(int? vehicleId = null, int? driverId = null, int? tripId = null)
    {
        ViewBag.VehicleId = new SelectList(
            await _db.Vehicles.OrderBy(v => v.GarageNumber)
                .Select(v => new { v.Id, Title = v.GarageNumber + " · " + v.LicensePlate }).ToListAsync(),
            "Id", "Title", vehicleId);

        ViewBag.DriverId = new SelectList(
            await _db.Drivers.OrderBy(d => d.FullName).ToListAsync(),
            "Id", "FullName", driverId);

        ViewBag.TripId = new SelectList(
            await _db.Trips.Include(t => t.Route)
                .OrderByDescending(t => t.PlannedStartAt)
                .Take(100)
                .Select(t => new { t.Id, Title = t.TripNumber + " · №" + (t.Route != null ? t.Route.Number : "") }).ToListAsync(),
            "Id", "Title", tripId);
    }
}
