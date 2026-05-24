using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Enums;

namespace PermTransit.Controllers;

[Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Manager}")]
public class MapController : Controller
{
    private readonly ApplicationDbContext _db;

    public MapController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.ActiveTrips = await _db.Trips.CountAsync(t => t.Status == TripStatus.InProgress);
        ViewBag.RoutesCount = await _db.Routes.CountAsync(r => r.IsActive);
        ViewBag.StopsCount = await _db.RouteStops.CountAsync();
        return View();
    }

    // GET: /Map/RoutesJson — JSON c маршрутами + остановками для рендера на карте
    [HttpGet]
    public async Task<IActionResult> RoutesJson()
    {
        var routes = await _db.Routes
            .Where(r => r.IsActive)
            .Include(r => r.Stops)
            .Include(r => r.Carrier)
            .AsNoTracking()
            .OrderBy(r => r.Number)
            .ToListAsync();

        var payload = routes.Select(r => new
        {
            id = r.Id,
            number = r.Number,
            name = r.Name,
            carrier = r.Carrier?.ShortName,
            lengthKm = r.LengthKm,
            color = PickRouteColor(r.Id),
            stops = r.Stops
                .OrderBy(s => s.OrderIndex)
                .Select(s => new
                {
                    id = s.Id,
                    name = s.Name,
                    order = s.OrderIndex,
                    lat = (double)s.Latitude,
                    lng = (double)s.Longitude,
                    arrivalMin = s.EstArrivalFromStartMin
                }).ToList()
        }).ToList();

        return Json(payload);
    }

    // GET: /Map/LiveTripsJson — активные рейсы с оценкой текущей позиции
    [HttpGet]
    public async Task<IActionResult> LiveTripsJson()
    {
        var trips = await _db.Trips
            .Where(t => t.Status == TripStatus.InProgress)
            .Include(t => t.Route).ThenInclude(r => r!.Stops)
            .Include(t => t.Vehicle)
            .Include(t => t.Driver)
            .AsNoTracking()
            .ToListAsync();

        var nowUtc = DateTime.UtcNow;
        var payload = trips.Select(t =>
        {
            var stops = t.Route!.Stops.OrderBy(s => s.OrderIndex).ToList();
            var (lat, lng, progress) = InterpolatePosition(stops, t.PlannedStartAt, t.PlannedEndAt, nowUtc);
            return new
            {
                id = t.Id,
                tripNumber = t.TripNumber,
                routeNumber = t.Route!.Number,
                routeName = t.Route.Name,
                vehicle = $"{t.Vehicle?.GarageNumber} · {t.Vehicle?.LicensePlate}",
                driver = t.Driver?.FullName,
                lat,
                lng,
                progress,
                color = PickRouteColor(t.RouteId)
            };
        }).Where(p => p.lat != 0 || p.lng != 0).ToList();

        return Json(payload);
    }

    private static string PickRouteColor(int routeId)
    {
        // Стабильный цвет по id
        var palette = new[] { "#1E88E5", "#43A047", "#E53935", "#FB8C00", "#8E24AA", "#00ACC1", "#FDD835", "#6D4C41" };
        return palette[Math.Abs(routeId) % palette.Length];
    }

    private static (double lat, double lng, int progressPct) InterpolatePosition(
        List<PermTransit.Models.Entities.RouteStop> stops,
        DateTime plannedStart,
        DateTime plannedEnd,
        DateTime nowUtc)
    {

        if (stops.Count == 0) return (0, 0, 0);
        if (stops.Count == 1) return ((double)stops[0].Latitude, (double)stops[0].Longitude, 0);

        var startUtc = DateTime.SpecifyKind(plannedStart, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(plannedEnd, DateTimeKind.Utc);
        var total = (endUtc - startUtc).TotalSeconds;
        var elapsed = (nowUtc - startUtc).TotalSeconds;
        var progress = total <= 0 ? 0 : Math.Clamp(elapsed / total, 0, 1);

        // Если рейс уже завершён по времени — возвращаем последнюю остановку
        if (nowUtc >= endUtc)
        {
            var last = stops.Last();
            return ((double)last.Latitude, (double)last.Longitude, 100);
        }

        // Если рейс ещё не начался — возвращаем первую остановку
        if (nowUtc <= startUtc)
        {
            var first = stops.First();
            return ((double)first.Latitude, (double)first.Longitude, 0);
        }

        // Найти два соседних stop'а по времени
        var virtualIndex = progress * (stops.Count - 1);
        var i = (int)Math.Floor(virtualIndex);
        i = Math.Clamp(i, 0, stops.Count - 2);
        var t = virtualIndex - i;

        var a = stops[i];
        var b = stops[i + 1];
        var lat = (double)a.Latitude + ((double)b.Latitude - (double)a.Latitude) * t;
        var lng = (double)a.Longitude + ((double)b.Longitude - (double)a.Longitude) * t;
        return (lat, lng, (int)(progress * 100));
    }
}
