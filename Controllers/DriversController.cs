using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;

namespace PermTransit.Controllers;

[Authorize(Roles = $"{UserRoles.Administrator},{UserRoles.Dispatcher},{UserRoles.Manager}")]
public class DriversController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public DriversController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(
    string? search, DriverStatus? status, int? carrierId,
    string sortBy = "FullName", string sortOrder = "asc")
    {
        var query = _db.Drivers.Include(d => d.Carrier).AsNoTracking().AsQueryable();

        // Фильтры
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(d => d.FullName.ToLower().Contains(s) || d.LicenseNumber.Contains(s));
        }
        if (status.HasValue) query = query.Where(d => d.Status == status);
        if (carrierId.HasValue) query = query.Where(d => d.CarrierId == carrierId);

        // 🔧 Сортировка
        bool isDesc = sortOrder != "asc";
        switch (sortBy.ToLower())
        {
            case "fullname":
                query = isDesc ? query.OrderByDescending(d => d.FullName) : query.OrderBy(d => d.FullName);
                break;
            case "personnelnumber":
                query = isDesc ? query.OrderByDescending(d => d.PersonnelNumber) : query.OrderBy(d => d.PersonnelNumber);
                break;
            case "licensenumber":
                query = isDesc ? query.OrderByDescending(d => d.LicenseNumber) : query.OrderBy(d => d.LicenseNumber);
                break;
            case "experience":
                query = isDesc ? query.OrderByDescending(d => d.Experience) : query.OrderBy(d => d.Experience);
                break;
            case "carrier":
                query = isDesc ? query.OrderByDescending(d => d.Carrier!.ShortName) : query.OrderBy(d => d.Carrier!.ShortName);
                break;
            case "status":
                query = isDesc ? query.OrderByDescending(d => d.Status) : query.OrderBy(d => d.Status);
                break;
            default:
                query = query.OrderBy(d => d.FullName);
                break;
        }

        // ViewBag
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
        var driver = await _db.Drivers
            .Include(d => d.Carrier)
            .Include(d => d.User)
            .Include(d => d.Assignments).ThenInclude(a => a.Vehicle!).ThenInclude(v => v.Model!).ThenInclude(m => m.Brand)
            .Include(d => d.Trips.Take(10).OrderByDescending(t => t.PlannedStartAt))
            .FirstOrDefaultAsync(d => d.Id == id);
        if (driver == null) return NotFound();
        return View(driver);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Create()
    {
        await LoadCarriersAsync();
        await LoadLicenseCategoriesAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Create(Driver driver, string? email, string? password)
    {
        ViewBag.Email = email;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ModelState.AddModelError("", "Email и пароль обязательны.");
            await LoadCarriersAsync(driver.CarrierId);
            return View(driver);
        }

        // 🔧 ИСПРАВЛЕНИЕ: Очищаем ModelState от ложных ошибок
        // (если какие-то поля не передаются из формы, но не критичны)
        foreach (var key in ModelState.Keys.ToList())
        {
            if (key.Contains("Account") || key.Contains("Аккаунт"))
            {
                ModelState[key].Errors.Clear();
            }
        }

        if (ModelState.IsValid)
        {
            var existingUser = await _userManager.FindByEmailAsync(email);
            if (existingUser != null)
            {
                ModelState.AddModelError("", $"Пользователь {email} уже существует.");
                await LoadCarriersAsync(driver.CarrierId);
                return View(driver);
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = driver.FullName,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };

            var result = await _userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                foreach (var err in result.Errors)
                    ModelState.AddModelError("", err.Description);

                await LoadCarriersAsync(driver.CarrierId);
                return View(driver);
            }

            await _userManager.AddToRoleAsync(user, UserRoles.Driver);

            driver.UserId = user.Id;
            driver.CreatedAt = DateTime.UtcNow;

            _db.Add(driver);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Водитель {driver.FullName} добавлен.";
            return RedirectToAction(nameof(Index));
        }

        await LoadCarriersAsync(driver.CarrierId);
        await LoadLicenseCategoriesAsync(driver.LicenseCategory);
        return View(driver);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var driver = await _db.Drivers.FindAsync(id);
        if (driver == null) return NotFound();
        await LoadCarriersAsync(driver.CarrierId);
        await LoadLicenseCategoriesAsync(driver.LicenseCategory);
        return View(driver);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Edit(int id, Driver driver)
    {
        if (id != driver.Id) return NotFound();

        if (ModelState.IsValid)
        {
            var existingDriver = await _db.Drivers.FindAsync(id);
            if (existingDriver == null) return NotFound();

            // Обновляем данные водителя
            existingDriver.FullName = driver.FullName;
            existingDriver.BirthDate = driver.BirthDate;
            existingDriver.Phone = driver.Phone;
            existingDriver.PersonnelNumber = driver.PersonnelNumber;
            existingDriver.PassportNumber = driver.PassportNumber;
            existingDriver.LicenseNumber = driver.LicenseNumber;
            existingDriver.LicenseCategory = driver.LicenseCategory;
            existingDriver.LicenseIssueDate = driver.LicenseIssueDate;
            existingDriver.LicenseExpiryDate = driver.LicenseExpiryDate;
            existingDriver.HireDate = driver.HireDate;
            existingDriver.DismissalDate = driver.DismissalDate;
            existingDriver.Experience = driver.Experience;
            existingDriver.Status = driver.Status;
            existingDriver.CarrierId = driver.CarrierId;
            existingDriver.UpdatedAt = DateTime.UtcNow;

            // Синхронизируем имя в ApplicationUser
            var user = await _userManager.FindByIdAsync(existingDriver.UserId);
            if (user != null)
            {
                user.FullName = driver.FullName;
                await _userManager.UpdateAsync(user);
            }

            await _db.SaveChangesAsync();
            TempData["Success"] = "Водитель обновлён.";
            return RedirectToAction(nameof(Index));
        }

        await LoadCarriersAsync(driver.CarrierId);
        await LoadLicenseCategoriesAsync(driver.LicenseCategory);
        return View(driver);
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var driver = await _db.Drivers
            .Include(d => d.Carrier)
            .Include(d => d.Trips)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (driver == null) return NotFound();
        return View(driver);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken, Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var driver = await _db.Drivers.Include(d => d.Trips).FirstOrDefaultAsync(d => d.Id == id);
        if (driver == null) return NotFound();
        if (driver.Trips.Any())
        {
            TempData["Error"] = $"Нельзя удалить водителя: есть {driver.Trips.Count} рейсов. Установите статус «Уволен».";
            return RedirectToAction(nameof(Index));
        }
        _db.Remove(driver);
        // Также удалим связанного User
        var user = await _userManager.FindByIdAsync(driver.UserId);
        if (user != null) await _userManager.DeleteAsync(user);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Водитель удалён.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadCarriersAsync(int? selected = null)
    {
        ViewBag.CarrierId = new SelectList(
            await _db.Carriers.OrderBy(c => c.ShortName).ToListAsync(),
            "Id", "ShortName", selected);
    }

    private async Task LoadLicenseCategoriesAsync(string? selected = null)
    {
        var categories = new List<string>
    {
        "A", "B", "C", "D",
        "BE", "CE", "DE",
        "A1", "B1", "C1", "D1",
        "C1E", "D1E", "M", "Tm", "Tb"
    };

        ViewBag.LicenseCategories = new SelectList(categories, selected);
    }
}
