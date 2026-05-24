using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PermTransit.Data;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;
using PermTransit.Models.ViewModels;

namespace PermTransit.Controllers;

[Authorize(Roles = UserRoles.Administrator)]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ApplicationDbContext _db;

    public UsersController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ApplicationDbContext db)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _db = db;
    }

    [Authorize(Roles = UserRoles.Administrator)]
    public async Task<IActionResult> Index(
    string? search, string? roleFilter,
    string sortBy = "FullName", string sortOrder = "asc")
    {
        var users = _userManager.Users.AsNoTracking().AsQueryable();
        var roles = await _roleManager.Roles.ToListAsync();

        // Поиск
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            users = users.Where(u => u.FullName.ToLower().Contains(s) || u.Email!.ToLower().Contains(s));
        }

        // Фильтр по роли
        if (!string.IsNullOrWhiteSpace(roleFilter))
        {
            var roleUsers = await _userManager.GetUsersInRoleAsync(roleFilter);
            var roleUserIds = roleUsers.Select(u => u.Id).ToList();
            users = users.Where(u => roleUserIds.Contains(u.Id));
        }

        // 🔧 Сортировка
        bool isDesc = sortOrder != "asc";
        switch (sortBy.ToLower())
        {
            case "fullname":
                users = isDesc ? users.OrderByDescending(u => u.FullName) : users.OrderBy(u => u.FullName);
                break;
            case "email":
                users = isDesc ? users.OrderByDescending(u => u.Email) : users.OrderBy(u => u.Email);
                break;
            case "createdat":
                users = isDesc ? users.OrderByDescending(u => u.CreatedAt) : users.OrderBy(u => u.CreatedAt);
                break;
            default:
                users = users.OrderBy(u => u.FullName);
                break;
        }

        var userList = await users.ToListAsync();

        // Для каждого пользователя получаем роли
        var model = new List<UserListItem>();
        foreach (var user in userList)
        {
            var userRoles = await _userManager.GetRolesAsync(user);
            model.Add(new UserListItem
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email!,
                Roles = userRoles.ToList(),
                CreatedAt = user.CreatedAt
            });
        }

        ViewBag.SortBy = sortBy;
        ViewBag.SortOrder = sortOrder;
        ViewBag.Search = search;
        ViewBag.RoleFilter = roleFilter;
        ViewBag.Roles = new SelectList(roles, "Name", "Name", roleFilter);

        return View(model);
    }

    public IActionResult Create()
    {
        ViewBag.Roles = new SelectList(UserRoles.All);
        return View(new UserCreateViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateViewModel vm)
    {
        ViewBag.Roles = new SelectList(UserRoles.All, vm.Role);
        if (!ModelState.IsValid) return View(vm);

        if (!UserRoles.All.Contains(vm.Role))
        {
            ModelState.AddModelError(nameof(vm.Role), "Неизвестная роль.");
            return View(vm);
        }

        var user = new ApplicationUser
        {
            UserName = vm.Email,
            Email = vm.Email,
            EmailConfirmed = true,
            FullName = vm.FullName,
            CreatedAt = DateTime.UtcNow
        };
        var result = await _userManager.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
            return View(vm);
        }

        if (!await _roleManager.RoleExistsAsync(vm.Role))
            await _roleManager.CreateAsync(new IdentityRole(vm.Role));

        await _userManager.AddToRoleAsync(user, vm.Role);

        TempData["Success"] = $"Пользователь {user.FullName} создан.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(string id)
    {
        if (string.IsNullOrEmpty(id)) return NotFound();
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();
        var roles = await _userManager.GetRolesAsync(user);

        var vm = new UserEditViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? "",
            Role = roles.FirstOrDefault() ?? UserRoles.Dispatcher,
            CurrentRoles = roles
        };
        ViewBag.Roles = new SelectList(UserRoles.All, vm.Role);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UserEditViewModel vm)
    {
        ViewBag.Roles = new SelectList(UserRoles.All, vm.Role);
        if (!ModelState.IsValid) return View(vm);

        var user = await _userManager.FindByIdAsync(vm.Id);
        if (user == null) return NotFound();

        user.FullName = vm.FullName;
        user.Email = vm.Email;
        user.UserName = vm.Email;
        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            foreach (var e in updateResult.Errors) ModelState.AddModelError("", e.Description);
            return View(vm);
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (!currentRoles.Contains(vm.Role) || currentRoles.Count > 1)
        {
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!await _roleManager.RoleExistsAsync(vm.Role))
                await _roleManager.CreateAsync(new IdentityRole(vm.Role));
            await _userManager.AddToRoleAsync(user, vm.Role);
        }

        TempData["Success"] = $"Пользователь {user.FullName} обновлён.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> ResetPassword(string id)
    {
        if (string.IsNullOrEmpty(id)) return NotFound();
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();
        return View(new UserResetPasswordViewModel
        {
            Id = user.Id,
            FullName = user.FullName
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(UserResetPasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await _userManager.FindByIdAsync(vm.Id);
        if (user == null) return NotFound();
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, vm.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
            return View(vm);
        }
        TempData["Success"] = $"Пароль пользователя {user.FullName} сброшен.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(string id)
    {
        if (string.IsNullOrEmpty(id)) return NotFound();
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();
        var isDriver = await _db.Drivers.AnyAsync(d => d.UserId == user.Id);
        ViewBag.IsDriver = isDriver;
        ViewBag.Roles = await _userManager.GetRolesAsync(user);
        return View(user);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        // Prevent self-delete
        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "Нельзя удалить самого себя.";
            return RedirectToAction(nameof(Index));
        }

        if (await _db.Drivers.AnyAsync(d => d.UserId == user.Id))
        {
            TempData["Error"] = "Пользователь привязан к профилю водителя. Сначала удалите водителя.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join("; ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }
        TempData["Success"] = "Пользователь удалён.";
        return RedirectToAction(nameof(Index));
    }
}
