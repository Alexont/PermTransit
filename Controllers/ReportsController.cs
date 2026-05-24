using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Enums;

namespace PermTransit.Controllers;

[Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Manager}")]
public class ReportsController : Controller
{
    private readonly ApplicationDbContext _db;
    public ReportsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(DateTime? from, DateTime? to)
    {
        var fromUtc = (from ?? DateTime.UtcNow.Date.AddDays(-30)).ToUniversalTime();
        var toUtc = (to ?? DateTime.UtcNow.Date.AddDays(1)).ToUniversalTime();
        fromUtc = DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc);
        toUtc = DateTime.SpecifyKind(toUtc, DateTimeKind.Utc);

        // 1. KPI
        var tripsInRange = _db.Trips.Where(t => t.PlannedStartAt >= fromUtc && t.PlannedStartAt <= toUtc);
        var refuelingsInRange = _db.Refuelings.Where(r => r.RefueledAt >= fromUtc && r.RefueledAt <= toUtc);

        ViewBag.From = fromUtc.ToString("yyyy-MM-dd");
        ViewBag.To = toUtc.ToString("yyyy-MM-dd");
        ViewBag.TotalTrips = await tripsInRange.CountAsync();
        ViewBag.CompletedTrips = await tripsInRange.CountAsync(t => t.Status == TripStatus.Completed);
        ViewBag.CancelledTrips = await tripsInRange.CountAsync(t => t.Status == TripStatus.Cancelled);
        ViewBag.TotalDistance = await tripsInRange.Where(t => t.Status == TripStatus.Completed).SumAsync(t => (decimal?)t.Distance) ?? 0m;
        ViewBag.TotalLiters = await refuelingsInRange.SumAsync(r => (decimal?)r.Liters) ?? 0m;
        ViewBag.TotalCost = await refuelingsInRange.SumAsync(r => (decimal?)r.TotalCost) ?? 0m;

        // 2. Breakdown по маршрутам
        var routeStats = await _db.Trips
            .Where(t => t.PlannedStartAt >= fromUtc && t.PlannedStartAt <= toUtc)
            .GroupBy(t => new { t.RouteId, t.Route!.Number, t.Route.Name })
            .Select(g => new
            {
                g.Key.RouteId,
                g.Key.Number,
                g.Key.Name,
                TotalTrips = g.Count(),
                Completed = g.Count(t => t.Status == TripStatus.Completed),
                Cancelled = g.Count(t => t.Status == TripStatus.Cancelled),
                Distance = g.Where(t => t.Status == TripStatus.Completed).Sum(t => (decimal?)t.Distance) ?? 0m
            })
            .OrderByDescending(x => x.TotalTrips)
            .ToListAsync();
        ViewBag.RouteStats = routeStats;

        // 3. Breakdown по водителям
        var driverStats = await _db.Trips
            .Where(t => t.PlannedStartAt >= fromUtc && t.PlannedStartAt <= toUtc)
            .GroupBy(t => new { t.DriverId, t.Driver!.FullName })
            .Select(g => new
            {
                g.Key.DriverId,
                g.Key.FullName,
                TotalTrips = g.Count(),
                Completed = g.Count(t => t.Status == TripStatus.Completed),
                Distance = g.Where(t => t.Status == TripStatus.Completed).Sum(t => (decimal?)t.Distance) ?? 0m
            })
            .OrderByDescending(x => x.TotalTrips)
            .Take(10)
            .ToListAsync();
        ViewBag.DriverStats = driverStats;

        return View();
    }

    // GET: /Reports/ExportTrips.xlsx?from=...&to=...
    public async Task<IActionResult> ExportTrips(DateTime? from, DateTime? to)
    {
        var fromUtc = DateTime.SpecifyKind((from ?? DateTime.UtcNow.Date.AddDays(-30)), DateTimeKind.Utc);
        var toUtc = DateTime.SpecifyKind((to ?? DateTime.UtcNow.Date.AddDays(1)), DateTimeKind.Utc);

        var trips = await _db.Trips
            .Where(t => t.PlannedStartAt >= fromUtc && t.PlannedStartAt <= toUtc)
            .Include(t => t.Route).ThenInclude(r => r!.Carrier)
            .Include(t => t.Vehicle)
            .Include(t => t.Driver)
            .OrderBy(t => t.PlannedStartAt)
            .AsNoTracking()
            .ToListAsync();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Рейсы");

        // Title
        ws.Cell("A1").Value = "Отчёт по рейсам";
        ws.Cell("A1").Style.Font.Bold = true;
        ws.Cell("A1").Style.Font.FontSize = 14;
        ws.Range("A1:I1").Merge();

        ws.Cell("A2").Value = $"Период: {fromUtc:dd.MM.yyyy} — {toUtc:dd.MM.yyyy}";
        ws.Range("A2:I2").Merge();

        // Header row
        var headers = new[] { "№ рейса", "Маршрут", "Перевозчик", "Водитель", "Транспорт", "Плановое начало", "Плановое окончание", "Пробег, км", "Статус" };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(4, i + 1);
            cell.Value = headers[i];
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E88E5");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        // Data
        int row = 5;
        foreach (var t in trips)
        {
            ws.Cell(row, 1).Value = t.TripNumber;
            ws.Cell(row, 2).Value = $"№{t.Route?.Number} {t.Route?.Name}";
            ws.Cell(row, 3).Value = t.Route?.Carrier?.ShortName ?? "";
            ws.Cell(row, 4).Value = t.Driver?.FullName ?? "";
            ws.Cell(row, 5).Value = $"{t.Vehicle?.GarageNumber} · {t.Vehicle?.LicensePlate}";
            ws.Cell(row, 6).Value = t.PlannedStartAt.ToLocalTime();
            ws.Cell(row, 6).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
            ws.Cell(row, 7).Value = t.PlannedEndAt.ToLocalTime();
            ws.Cell(row, 7).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
            ws.Cell(row, 8).Value = t.Distance;
            ws.Cell(row, 9).Value = t.Status switch
            {
                TripStatus.Planned => "Запланирован",
                TripStatus.InProgress => "Выполняется",
                TripStatus.Completed => "Завершён",
                TripStatus.Cancelled => "Отменён",
                _ => t.Status.ToString()
            };
            row++;
        }

        // Totals row
        ws.Cell(row + 1, 1).Value = "Итого:";
        ws.Cell(row + 1, 1).Style.Font.Bold = true;
        ws.Cell(row + 1, 8).FormulaA1 = $"SUM(H5:H{row - 1})";
        ws.Cell(row + 1, 8).Style.Font.Bold = true;

        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(4);

        using var stream = new MemoryStream();
        wb.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"trips_{fromUtc:yyyyMMdd}_{toUtc:yyyyMMdd}.xlsx");
    }

    // GET: /Reports/ExportRefuelings.xlsx?from=...&to=...
    public async Task<IActionResult> ExportRefuelings(DateTime? from, DateTime? to)
    {
        var fromUtc = DateTime.SpecifyKind((from ?? DateTime.UtcNow.Date.AddDays(-30)), DateTimeKind.Utc);
        var toUtc = DateTime.SpecifyKind((to ?? DateTime.UtcNow.Date.AddDays(1)), DateTimeKind.Utc);

        var refuelings = await _db.Refuelings
            .Where(r => r.RefueledAt >= fromUtc && r.RefueledAt <= toUtc)
            .Include(r => r.Vehicle).ThenInclude(v => v!.Model).ThenInclude(m => m!.Brand)
            .Include(r => r.Driver)
            .Include(r => r.Trip)
            .OrderBy(r => r.RefueledAt)
            .AsNoTracking()
            .ToListAsync();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Заправки");

        ws.Cell("A1").Value = "Отчёт по заправкам";
        ws.Cell("A1").Style.Font.Bold = true;
        ws.Cell("A1").Style.Font.FontSize = 14;
        ws.Range("A1:H1").Merge();

        ws.Cell("A2").Value = $"Период: {fromUtc:dd.MM.yyyy} — {toUtc:dd.MM.yyyy}";
        ws.Range("A2:H2").Merge();

        var headers = new[] { "Дата", "АЗС", "Транспорт", "Водитель", "Рейс", "Литры", "Цена за литр, ₽", "Итого, ₽" };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(4, i + 1);
            cell.Value = headers[i];
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#43A047");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        int row = 5;
        foreach (var r in refuelings)
        {
            ws.Cell(row, 1).Value = r.RefueledAt.ToLocalTime();
            ws.Cell(row, 1).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
            ws.Cell(row, 2).Value = r.StationName;
            ws.Cell(row, 3).Value = $"{r.Vehicle?.GarageNumber} · {r.Vehicle?.LicensePlate}";
            ws.Cell(row, 4).Value = r.Driver?.FullName ?? "";
            ws.Cell(row, 5).Value = r.Trip?.TripNumber ?? "—";
            ws.Cell(row, 6).Value = r.Liters;
            ws.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 7).Value = r.PricePerLiter;
            ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 8).Value = r.TotalCost;
            ws.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }

        ws.Cell(row + 1, 1).Value = "Итого:";
        ws.Cell(row + 1, 1).Style.Font.Bold = true;
        ws.Cell(row + 1, 6).FormulaA1 = $"SUM(F5:F{row - 1})";
        ws.Cell(row + 1, 6).Style.NumberFormat.Format = "#,##0.00";
        ws.Cell(row + 1, 6).Style.Font.Bold = true;
        ws.Cell(row + 1, 8).FormulaA1 = $"SUM(H5:H{row - 1})";
        ws.Cell(row + 1, 8).Style.NumberFormat.Format = "#,##0.00";
        ws.Cell(row + 1, 8).Style.Font.Bold = true;

        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(4);

        using var stream = new MemoryStream();
        wb.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"refuelings_{fromUtc:yyyyMMdd}_{toUtc:yyyyMMdd}.xlsx");
    }

    // GET: /Reports/ExportFleet.xlsx
    public async Task<IActionResult> ExportFleet()
    {
        var vehicles = await _db.Vehicles
            .Include(v => v.Model).ThenInclude(m => m!.Brand)
            .Include(v => v.Carrier)
            .OrderBy(v => v.GarageNumber)
            .AsNoTracking()
            .ToListAsync();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Транспорт");

        ws.Cell("A1").Value = "Реестр автопарка";
        ws.Cell("A1").Style.Font.Bold = true;
        ws.Cell("A1").Style.Font.FontSize = 14;
        ws.Range("A1:J1").Merge();

        var headers = new[] { "Гаражный №", "Гос. номер", "Марка", "Модель", "Год", "Перевозчик", "Пробег, км", "Статус", "Срок ТО", "Срок ОСАГО" };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(3, i + 1);
            cell.Value = headers[i];
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#546E7A");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
        }

        int row = 4;
        foreach (var v in vehicles)
        {
            ws.Cell(row, 1).Value = v.GarageNumber;
            ws.Cell(row, 2).Value = v.LicensePlate;
            ws.Cell(row, 3).Value = v.Model?.Brand?.Name ?? "";
            ws.Cell(row, 4).Value = v.Model?.Name ?? "";
            ws.Cell(row, 5).Value = v.ProductionYear;
            ws.Cell(row, 6).Value = v.Carrier?.ShortName ?? "";
            ws.Cell(row, 7).Value = v.OdometerKm;
            ws.Cell(row, 8).Value = v.Status switch
            {
                VehicleStatus.Active => "В эксплуатации",
                VehicleStatus.Repair => "В ремонте",
                VehicleStatus.Decommissioned => "Списан",
                _ => v.Status.ToString()
            };
            if (v.TechInspectionExpiry.HasValue)
            {
                ws.Cell(row, 9).Value = v.TechInspectionExpiry.Value;
                ws.Cell(row, 9).Style.DateFormat.Format = "dd.MM.yyyy";
            }
            if (v.InsuranceExpiry.HasValue)
            {
                ws.Cell(row, 10).Value = v.InsuranceExpiry.Value;
                ws.Cell(row, 10).Style.DateFormat.Format = "dd.MM.yyyy";
            }
            row++;
        }

        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(3);

        using var stream = new MemoryStream();
        wb.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"fleet_{DateTime.Now:yyyyMMdd}.xlsx");
    }
}
