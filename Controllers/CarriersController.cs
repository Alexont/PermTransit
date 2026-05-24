using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;

namespace PermTransit.Controllers;

[Authorize(Roles = UserRoles.Administrator)]
public class CarriersController : Controller
{
    private readonly ApplicationDbContext _db;

    public CarriersController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(string? search)
    {
        var query = _db.Carriers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(c =>
                c.Name.ToLower().Contains(s) ||
                c.ShortName.ToLower().Contains(s) ||
                c.Inn.Contains(s));
        }
        var carriers = await query.OrderBy(c => c.ShortName).ToListAsync();
        ViewBag.Search = search;
        return View(carriers);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var carrier = await _db.Carriers
            .AsNoTracking()
            .Include(c => c.Vehicles)
            .Include(c => c.Drivers)
            .Include(c => c.Routes)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (carrier == null) return NotFound();
        return View(carrier);
    }

    public IActionResult Create()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Carrier carrier)
    {
        if (ModelState.IsValid)
        {
            if (await _db.Carriers.AnyAsync(c => c.Inn == carrier.Inn))
            {
                ModelState.AddModelError(nameof(Carrier.Inn), "Перевозчик с таким ИНН уже существует.");
                return View(carrier);
            }
            carrier.CreatedAt = DateTime.UtcNow;
            _db.Add(carrier);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Перевозчик «{carrier.ShortName}» добавлен.";
            return RedirectToAction(nameof(Index));
        }
        return View(carrier);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var carrier = await _db.Carriers.FindAsync(id);
        if (carrier == null) return NotFound();
        return View(carrier);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Carrier carrier)
    {
        if (id != carrier.Id) return NotFound();
        if (ModelState.IsValid)
        {
            try
            {
                carrier.UpdatedAt = DateTime.UtcNow;
                _db.Update(carrier);
                await _db.SaveChangesAsync();
                TempData["Success"] = $"Перевозчик «{carrier.ShortName}» обновлён.";
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _db.Carriers.AnyAsync(e => e.Id == carrier.Id)) return NotFound();
                throw;
            }
            return RedirectToAction(nameof(Index));
        }
        return View(carrier);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var carrier = await _db.Carriers
            .AsNoTracking()
            .Include(c => c.Vehicles)
            .Include(c => c.Drivers)
            .Include(c => c.Routes)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (carrier == null) return NotFound();
        return View(carrier);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var carrier = await _db.Carriers
            .Include(c => c.Vehicles)
            .Include(c => c.Drivers)
            .Include(c => c.Routes)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (carrier == null) return NotFound();

        if (carrier.Vehicles.Any() || carrier.Drivers.Any() || carrier.Routes.Any())
        {
            TempData["Error"] = $"Невозможно удалить «{carrier.ShortName}»: есть связанные ТС, водители или маршруты.";
            return RedirectToAction(nameof(Index));
        }

        _db.Carriers.Remove(carrier);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Перевозчик «{carrier.ShortName}» удалён.";
        return RedirectToAction(nameof(Index));
    }
}
