using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace PermTransit.Models.Entities;

/// <summary>
/// Пользователь системы — наследник IdentityUser с дополнительными полями.
/// Роли присваиваются через UserRoles (Driver / Dispatcher / Administrator / Manager).
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required]
    [StringLength(100)]
    [Display(Name = "ФИО")]
    public string FullName { get; set; } = string.Empty;

    [Display(Name = "Создан")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Навигационное свойство — если юзер является водителем, тут лежит его профиль.
    public Driver? DriverProfile { get; set; }
}
