using System.ComponentModel.DataAnnotations;

namespace PermTransit.Models.Entities;

/// <summary>
/// Перевозчик — организация, владеющая автобусами и обслуживающая маршруты.
/// </summary>
public class Carrier
{
    public int Id { get; set; }

    [Required]
    [StringLength(200)]
    [Display(Name = "Полное наименование")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    [Display(Name = "Краткое название")]
    public string ShortName { get; set; } = string.Empty;

    [Required]
    [StringLength(12)]
    [Display(Name = "ИНН")]
    public string Inn { get; set; } = string.Empty;

    [StringLength(9)]
    [Display(Name = "КПП")]
    public string? Kpp { get; set; }

    [StringLength(300)]
    [Display(Name = "Юридический адрес")]
    public string? Address { get; set; }

    [StringLength(100)]
    [Display(Name = "Директор")]
    public string? DirectorName { get; set; }

    [StringLength(20)]
    [Phone]
    [Display(Name = "Телефон")]
    public string? Phone { get; set; }

    [StringLength(100)]
    [EmailAddress]
    [Display(Name = "Email")]
    public string? Email { get; set; }

    [StringLength(50)]
    [Display(Name = "Номер договора")]
    public string? ContractNumber { get; set; }

    [Display(Name = "Дата договора")]
    [DataType(DataType.Date)]
    public DateTime? ContractDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Навигационные свойства
    public ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();
    public ICollection<Driver> Drivers { get; set; } = new List<Driver>();
    public ICollection<Route> Routes { get; set; } = new List<Route>();
}
