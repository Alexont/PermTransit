using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;

namespace PermTransit.Controllers;

[Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Manager}")]
public class VehiclesController : Controller
{
    private readonly ApplicationDbContext _db;
    public VehiclesController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(
    string? search, VehicleStatus? status, int? carrierId,
    string sortBy = "GarageNumber", string sortOrder = "asc")
    {
        var query = _db.Vehicles
            .Include(v => v.Model).ThenInclude(m => m!.Brand)
            .Include(v => v.Carrier)
            .AsNoTracking()
            .AsQueryable();

        // Фильтры
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(v => v.LicensePlate.ToLower().Contains(s) || v.GarageNumber.ToLower().Contains(s));
        }
        if (status.HasValue) query = query.Where(v => v.Status == status);
        if (carrierId.HasValue) query = query.Where(v => v.CarrierId == carrierId);

        // 🔧 Сортировка
        bool isDesc = sortOrder != "asc";
        switch (sortBy.ToLower())
        {
            case "garagenumber":
                query = isDesc ? query.OrderByDescending(v => v.GarageNumber) : query.OrderBy(v => v.GarageNumber);
                break;
            case "licenseplate":
                query = isDesc ? query.OrderByDescending(v => v.LicensePlate) : query.OrderBy(v => v.LicensePlate);
                break;
            case "model":
                query = isDesc ? query.OrderByDescending(v => v.Model!.Name) : query.OrderBy(v => v.Model!.Name);
                break;
            case "carrier":
                query = isDesc ? query.OrderByDescending(v => v.Carrier!.ShortName) : query.OrderBy(v => v.Carrier!.ShortName);
                break;
            case "productionyear":  
                query = isDesc ? query.OrderByDescending(v => v.ProductionYear) : query.OrderBy(v => v.ProductionYear);
                break;
            case "odometerkm":
                query = isDesc ? query.OrderByDescending(v => v.OdometerKm) : query.OrderBy(v => v.OdometerKm);
                break;
            case "status":
                query = isDesc ? query.OrderByDescending(v => v.Status) : query.OrderBy(v => v.Status);
                break;
            default:
                query = query.OrderBy(v => v.GarageNumber);
                break;
        }

        // ViewBag для View
        ViewBag.SortBy = sortBy;
        ViewBag.SortOrder = sortOrder;
        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.CarrierId = carrierId;

        ViewBag.Carriers = new SelectList(
            await _db.Carriers.OrderBy(c => c.ShortName).ToListAsync(),
            "Id", "ShortName", carrierId);

        return View(await query.ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var v = await _db.Vehicles
            .Include(x => x.Model!).ThenInclude(m => m.Brand)
            .Include(x => x.Carrier)
            .Include(x => x.Assignments).ThenInclude(a => a.Driver)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        return View(v);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Create()
    {
        await LoadLookupsAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Create(Vehicle vehicle)
    {
        if (ModelState.IsValid)
        {
            vehicle.CreatedAt = DateTime.UtcNow;
            _db.Add(vehicle);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"ТС {vehicle.LicensePlate} добавлено.";
            return RedirectToAction(nameof(Index));
        }
        await LoadLookupsAsync(vehicle.VehicleModelId, vehicle.CarrierId);
        return View(vehicle);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var vehicle = await _db.Vehicles.FindAsync(id);
        if (vehicle == null) return NotFound();
        await LoadLookupsAsync(vehicle.VehicleModelId, vehicle.CarrierId);
        return View(vehicle);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Edit(int id, Vehicle vehicle)
    {
        if (id != vehicle.Id) return NotFound();
        if (ModelState.IsValid)
        {
            vehicle.UpdatedAt = DateTime.UtcNow;
            _db.Update(vehicle);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"ТС {vehicle.LicensePlate} обновлено.";
            return RedirectToAction(nameof(Index));
        }
        await LoadLookupsAsync(vehicle.VehicleModelId, vehicle.CarrierId);
        return View(vehicle);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var v = await _db.Vehicles
            .Include(x => x.Model!).ThenInclude(m => m.Brand)
            .Include(x => x.Carrier)
            .Include(x => x.Trips)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        return View(v);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var v = await _db.Vehicles.Include(x => x.Trips).FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        if (v.Trips.Any())
        {
            TempData["Error"] = $"Нельзя удалить ТС: есть {v.Trips.Count} связанных рейсов. Установите статус «Списан».";
            return RedirectToAction(nameof(Index));
        }
        _db.Remove(v);
        await _db.SaveChangesAsync();
        TempData["Success"] = "ТС удалено.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadLookupsAsync(int? modelId = null, int? carrierId = null)
    {
        var models = await _db.VehicleModels.Include(m => m.Brand).OrderBy(m => m.Brand!.Name).ThenBy(m => m.Name).ToListAsync();
        ViewBag.VehicleModelId = new SelectList(
            models.Select(m => new { Id = m.Id, Name = $"{m.Brand!.Name} {m.Name}" }),
            "Id", "Name", modelId);
        ViewBag.CarrierId = new SelectList(
            await _db.Carriers.OrderBy(c => c.ShortName).ToListAsync(),
            "Id", "ShortName", carrierId);
    }
}
