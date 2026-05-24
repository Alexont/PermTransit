using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;

namespace PermTransit.Controllers;

[Authorize(Roles = UserRoles.Administrator)]
public class VehicleBrandsController : Controller
{
    private readonly ApplicationDbContext _db;
    public VehicleBrandsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(string sortBy = "Name", string sortOrder = "asc")
    {
        var query = _db.VehicleBrands
            .Include(b => b.Models)
            .AsNoTracking()
            .AsQueryable();

        bool isDesc = sortOrder != "asc";
        switch (sortBy.ToLower())
        {
            case "name":
                query = isDesc ? query.OrderByDescending(b => b.Name) : query.OrderBy(b => b.Name);
                break;
            case "country":
                query = isDesc ? query.OrderByDescending(b => b.Country) : query.OrderBy(b => b.Country);
                break;
            case "models":
                query = isDesc ? query.OrderByDescending(b => b.Models.Count) : query.OrderBy(b => b.Models.Count);
                break;
            default:
                query = query.OrderBy(b => b.Name);
                break;
        }

        ViewBag.SortBy = sortBy;
        ViewBag.SortOrder = sortOrder;
        return View(await query.ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var brand = await _db.VehicleBrands
            .Include(b => b.Models).ThenInclude(m => m.Vehicles)
            .FirstOrDefaultAsync(b => b.Id == id);
        if (brand == null) return NotFound();
        return View(brand);
    }

    public IActionResult Create() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VehicleBrand brand)
    {
        if (ModelState.IsValid)
        {
            _db.Add(brand);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Марка «{brand.Name}» добавлена.";
            return RedirectToAction(nameof(Index));
        }
        return View(brand);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var brand = await _db.VehicleBrands.FindAsync(id);
        if (brand == null) return NotFound();
        return View(brand);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VehicleBrand brand)
    {
        if (id != brand.Id) return NotFound();
        if (ModelState.IsValid)
        {
            _db.Update(brand);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Марка «{brand.Name}» обновлена.";
            return RedirectToAction(nameof(Index));
        }
        return View(brand);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var brand = await _db.VehicleBrands
            .Include(b => b.Models)
            .FirstOrDefaultAsync(b => b.Id == id);
        if (brand == null) return NotFound();
        return View(brand);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var brand = await _db.VehicleBrands.Include(b => b.Models).FirstOrDefaultAsync(b => b.Id == id);
        if (brand == null) return NotFound();
        if (brand.Models.Any())
        {
            TempData["Error"] = $"Нельзя удалить «{brand.Name}»: есть модели.";
            return RedirectToAction(nameof(Index));
        }
        _db.Remove(brand);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Марка «{brand.Name}» удалена.";
        return RedirectToAction(nameof(Index));
    }
}
