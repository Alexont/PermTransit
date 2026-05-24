using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using System.Text.Json;
using PermTransit.Models.Enums;
using System.Globalization;
using Route = PermTransit.Models.Entities.Route;
using PermTransit.Models.Entities;

namespace PermTransit.Controllers;

[Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Manager}")]
public class RoutesController : Controller
{
    private readonly ApplicationDbContext _db;
    public RoutesController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var routes = await _db.Routes
            .Include(r => r.Carrier)
            .Include(r => r.Stops)
            .AsNoTracking()
            .OrderBy(r => r.Number)
            .ToListAsync();
        return View(routes);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var route = await _db.Routes
            .Include(r => r.Carrier)
            .Include(r => r.Stops.OrderBy(s => s.OrderIndex))
            .FirstOrDefaultAsync(r => r.Id == id);
        if (route == null) return NotFound();
        return View(route);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Create()
    {
        await LoadCarriersAsync();
        return View(new Route());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Create(Route route,
    [FromForm(Name = "LengthKm")] string? lengthKmInput,
    [FromForm(Name = "BaseFare")] string? baseFareInput)
    {
        if (!string.IsNullOrWhiteSpace(lengthKmInput))
        {
            ModelState.Remove("LengthKm"); // Удаляем ошибку авто-биндинга
            if (decimal.TryParse(lengthKmInput.Replace(',', '.'),
                NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                route.LengthKm = parsed;
            }
            else
            {
                ModelState.AddModelError("LengthKm", "Неверный формат числа");
            }
        }

        if (!string.IsNullOrWhiteSpace(baseFareInput))
        {
            ModelState.Remove("BaseFare");
            if (decimal.TryParse(baseFareInput.Replace(',', '.'),
                NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                route.BaseFare = parsed;
            }
            else
            {
                ModelState.AddModelError("BaseFare", "Неверный формат числа");
            }
        }

        var existingRoute = await _db.Routes.FirstOrDefaultAsync(r => r.Number == route.Number);
        if (existingRoute != null)
        {
            ModelState.AddModelError(nameof(Route.Number), $"Маршрут №{route.Number} уже существует. Используйте другой номер.");
            await LoadCarriersAsync(route.CarrierId);
            return View(route);
        }

        if (ModelState.IsValid)
        {
            route.CreatedAt = DateTime.UtcNow;
            _db.Add(route);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Маршрут №{route.Number} добавлен.";
            return RedirectToAction(nameof(Index));
        }
        await LoadCarriersAsync(route.CarrierId);
        return View(route);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var route = await _db.Routes.FindAsync(id);
        if (route == null) return NotFound();
        await LoadCarriersAsync(route.CarrierId);
        return View(route);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Edit(int id, Route route,
    [FromForm(Name = "LengthKm")] string? lengthKmInput,
    [FromForm(Name = "BaseFare")] string? baseFareInput)
    {
        if (id != route.Id) return NotFound();

        if (!string.IsNullOrWhiteSpace(lengthKmInput))
        {
            ModelState.Remove("LengthKm");
            if (decimal.TryParse(lengthKmInput.Replace(',', '.'),
                NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                route.LengthKm = parsed;
            }
            else
            {
                ModelState.AddModelError("LengthKm", "Неверный формат числа");
            }
        }

        if (!string.IsNullOrWhiteSpace(baseFareInput))
        {
            ModelState.Remove("BaseFare");
            if (decimal.TryParse(baseFareInput.Replace(',', '.'),
                NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                route.BaseFare = parsed;
            }
            else
            {
                ModelState.AddModelError("BaseFare", "Неверный формат числа");
            }
        }

        var existingRoute = await _db.Routes.FirstOrDefaultAsync(r => r.Number == route.Number && r.Id != route.Id);
        if (existingRoute != null)
        {
            ModelState.AddModelError(nameof(Route.Number), $"Маршрут №{route.Number} уже существует. Используйте другой номер.");
            await LoadCarriersAsync(route.CarrierId);
            return View(route);
        }

        if (ModelState.IsValid)
        {
            route.UpdatedAt = DateTime.UtcNow;
            _db.Update(route);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Маршрут №{route.Number} обновлён.";
            return RedirectToAction(nameof(Index));
        }
        await LoadCarriersAsync(route.CarrierId);
        return View(route);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var route = await _db.Routes
            .Include(r => r.Carrier)
            .Include(r => r.Stops)
            .Include(r => r.Trips)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (route == null) return NotFound();
        return View(route);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var route = await _db.Routes.Include(r => r.Trips).FirstOrDefaultAsync(r => r.Id == id);
        if (route == null) return NotFound();
        if (route.Trips.Any())
        {
            TempData["Error"] = $"Нельзя удалить маршрут: есть {route.Trips.Count} рейсов. Деактивируйте его вместо удаления.";
            return RedirectToAction(nameof(Index));
        }
        _db.Remove(route);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Маршрут удалён.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadCarriersAsync(int? selected = null)
    {
        ViewBag.CarrierId = new SelectList(
            await _db.Carriers.OrderBy(c => c.ShortName).ToListAsync(),
            "Id", "ShortName", selected);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> AddStops(int id)
    {
        var route = await _db.Routes
            .Include(r => r.Stops)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (route == null) return NotFound();
        return View(route);
    }

    // Метод для сохранения остановок
    [HttpPost]
    //[HttpPost]
    //[HttpPost]
    public async Task<IActionResult> SaveStops([FromBody] JsonElement json)
    {
        try
        {
            var routeId = json.GetProperty("id").GetInt32();
            var stopsJson = json.GetProperty("stops");

            var stops = new List<RouteStop>();
            foreach (var stopElem in stopsJson.EnumerateArray())
            {
                var lat = stopElem.GetProperty("latitude").GetDouble();
                var lng = stopElem.GetProperty("longitude").GetDouble();
                var name = stopElem.GetProperty("name").GetString();
                var order = stopElem.GetProperty("order").GetInt32();

                stops.Add(new RouteStop
                {
                    RouteId = routeId,
                    Latitude = (decimal)lat,
                    Longitude = (decimal)lng,
                    Name = name ?? $"Остановка {order}",
                    OrderIndex = order,
                    EstArrivalFromStartMin = order * 3
                });
            }

            if (stops.Count < 2)
                return BadRequest("Минимум 2 остановки");

            var oldStops = _db.RouteStops.Where(s => s.RouteId == routeId);
            _db.RouteStops.RemoveRange(oldStops);

            _db.RouteStops.AddRange(stops);
            await _db.SaveChangesAsync();

            return Ok(new { success = true, count = stops.Count });
        }
        catch (Exception ex)
        {
            return BadRequest("Ошибка: " + ex.Message);
        }
    }
}
