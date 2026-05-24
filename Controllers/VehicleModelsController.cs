using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;
using System.Globalization;

namespace PermTransit.Controllers;

[Authorize(Roles = UserRoles.Administrator)]
public class VehicleModelsController : Controller
{
    private readonly ApplicationDbContext _db;
    public VehicleModelsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(
    int? brandId, string sortBy = "Name", string sortOrder = "asc")
    {
        var query = _db.VehicleModels
            .Include(m => m.Brand)
            .AsNoTracking()
            .AsQueryable();

        if (brandId.HasValue)
            query = query.Where(m => m.VehicleBrandId == brandId);

        // 🔧 Сортировка (исправленные имена свойств!)
        bool isDesc = sortOrder != "asc";
        switch (sortBy.ToLower())
        {
            case "brand":
                query = isDesc
                    ? query.OrderByDescending(m => m.Brand!.Name)
                    : query.OrderBy(m => m.Brand!.Name);
                break;
            case "name":
                query = isDesc
                    ? query.OrderByDescending(m => m.Name)
                    : query.OrderBy(m => m.Name);
                break;
            case "capacity":
                query = isDesc
                    ? query.OrderByDescending(m => m.Capacity)
                    : query.OrderBy(m => m.Capacity);
                break;
            case "seatscount":
                query = isDesc
                    ? query.OrderByDescending(m => m.SeatsCount)
                    : query.OrderBy(m => m.SeatsCount);
                break;
            case "fueltype":
                query = isDesc
                    ? query.OrderByDescending(m => m.FuelType)
                    : query.OrderBy(m => m.FuelType);
                break;
            case "normconsumption":
                query = isDesc
                    ? query.OrderByDescending(m => m.NormConsumption)
                    : query.OrderBy(m => m.NormConsumption);
                break;
            default:
                query = query.OrderBy(m => m.Brand!.Name).ThenBy(m => m.Name);
                break;
        }

        var models = await query.ToListAsync();

        ViewBag.SortBy = sortBy;
        ViewBag.SortOrder = sortOrder;
        ViewBag.BrandId = brandId;
        ViewBag.Brands = new SelectList(
            await _db.VehicleBrands.OrderBy(b => b.Name).ToListAsync(),
            "Id", "Name", brandId);

        return View(models);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var model = await _db.VehicleModels
            .Include(m => m.Brand)
            .Include(m => m.Vehicles)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (model == null) return NotFound();
        return View(model);
    }

    public async Task<IActionResult> Create()
    {
        await LoadBrandsAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
    [Bind("VehicleBrandId,Name,FuelType")] VehicleModel model,
    string? Capacity,
    string? SeatsCount,
    string? NormConsumption)
    {
        // Конвертируем все числовые поля из строк
        if (!string.IsNullOrWhiteSpace(Capacity))
            model.Capacity = Convert.ToInt32(Capacity);

        if (!string.IsNullOrWhiteSpace(SeatsCount))
            model.SeatsCount = Convert.ToInt32(SeatsCount);

        if (!string.IsNullOrWhiteSpace(NormConsumption))
        {
            if (decimal.TryParse(NormConsumption.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                model.NormConsumption = parsed;

                // Валидация в зависимости от типа топлива
                if (model.FuelType == FuelType.Electric)
                {
                    if (model.NormConsumption <= 0 || model.NormConsumption > 500)
                        ModelState.AddModelError("NormConsumption", "Мощность должна быть от 0.1 до 500 кВт");
                }
                else
                {
                    if (model.NormConsumption <= 0 || model.NormConsumption > 200)
                        ModelState.AddModelError("NormConsumption", "Расход должен быть от 0.1 до 200 л/100км");
                }
            }
            else
            {
                ModelState.AddModelError("NormConsumption", "Неверный формат числа");
            }
        }

        if (ModelState.IsValid)
        {
            _db.Add(model);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Модель «{model.Name}» добавлена.";
            return RedirectToAction(nameof(Index));
        }
        await LoadBrandsAsync(model.VehicleBrandId);
        return View(model);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var model = await _db.VehicleModels.FindAsync(id);
        if (model == null) return NotFound();
        await LoadBrandsAsync(model.VehicleBrandId);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
    int id,
    [Bind("Id,VehicleBrandId,Name,FuelType")] VehicleModel model,
    string? Capacity,
    string? SeatsCount,
    string? NormConsumption)
    {
        if (id != model.Id) return NotFound();

        if (!string.IsNullOrWhiteSpace(Capacity))
            model.Capacity = Convert.ToInt32(Capacity);

        if (!string.IsNullOrWhiteSpace(SeatsCount))
            model.SeatsCount = Convert.ToInt32(SeatsCount);

        if (!string.IsNullOrWhiteSpace(NormConsumption))
        {
            if (decimal.TryParse(NormConsumption.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                model.NormConsumption = parsed;

                // Валидация в зависимости от типа топлива
                if (model.FuelType == FuelType.Electric)
                {
                    if (model.NormConsumption <= 0 || model.NormConsumption > 500)
                        ModelState.AddModelError("NormConsumption", "Мощность должна быть от 0.1 до 500 кВт");
                }
                else
                {
                    if (model.NormConsumption <= 0 || model.NormConsumption > 200)
                        ModelState.AddModelError("NormConsumption", "Расход должен быть от 0.1 до 200 л/100км");
                }
            }
            else
            {
                ModelState.AddModelError("NormConsumption", "Неверный формат числа");
            }
        }

        if (ModelState.IsValid)
        {
            _db.Update(model);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Модель «{model.Name}» обновлена.";
            return RedirectToAction(nameof(Index));
        }
        await LoadBrandsAsync(model.VehicleBrandId);
        return View(model);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var model = await _db.VehicleModels
            .Include(m => m.Brand)
            .Include(m => m.Vehicles)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (model == null) return NotFound();
        return View(model);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var model = await _db.VehicleModels.Include(m => m.Vehicles).FirstOrDefaultAsync(m => m.Id == id);
        if (model == null) return NotFound();
        if (model.Vehicles.Any())
        {
            TempData["Error"] = $"Нельзя удалить «{model.Name}»: используется в {model.Vehicles.Count} ТС.";
            return RedirectToAction(nameof(Index));
        }
        _db.Remove(model);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Модель удалена.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadBrandsAsync(int? selected = null)
    {
        var brands = await _db.VehicleBrands.OrderBy(b => b.Name).ToListAsync();
        ViewBag.VehicleBrandId = new SelectList(brands, "Id", "Name", selected);
    }
}
