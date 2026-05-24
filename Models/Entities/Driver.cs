using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PermTransit.Models.Enums;

namespace PermTransit.Models.Entities;

/// <summary>
/// Водитель — связан 1:1 с ApplicationUser через UserId. Хранит профессиональные данные.
/// </summary>
public class Driver
{
    public int Id { get; set; }

    [Display(Name = "Аккаунт")]
    public string UserId { get; set; } = string.Empty;

    [ForeignKey(nameof(UserId))]
    public ApplicationUser? User { get; set; }

    [Required(ErrorMessage = "ФИО обязательно для заполнения")]
    [MinLength(3, ErrorMessage = "ФИО должно содержать минимум 3 символа")]
    [MaxLength(100, ErrorMessage = "ФИО не может превышать 100 символов")]
    [Display(Name = "ФИО")]
    public string FullName { get; set; } = string.Empty;

    [Display(Name = "Дата рождения")]
    [DataType(DataType.Date)]
    public DateTime BirthDate { get; set; }

    [StringLength(20)]
    [Phone]
    [Display(Name = "Телефон")]
    public string? Phone { get; set; }

    [StringLength(20)]
    [Display(Name = "Табельный №")]
    public string? PersonnelNumber { get; set; }

    [StringLength(20)]
    [Display(Name = "Серия и номер паспорта")]
    public string? PassportNumber { get; set; }

    [Required]
    [StringLength(20)]
    [Display(Name = "№ в/у")]
    public string LicenseNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(10)]
    [Display(Name = "Категория в/у")]
    public string LicenseCategory { get; set; } = "D";

    [Display(Name = "Дата выдачи в/у")]
    [DataType(DataType.Date)]
    public DateTime LicenseIssueDate { get; set; }

    [Display(Name = "Срок в/у")]
    [DataType(DataType.Date)]
    public DateTime LicenseExpiryDate { get; set; }

    [Display(Name = "Дата приёма")]
    [DataType(DataType.Date)]
    public DateTime HireDate { get; set; }

    [Display(Name = "Дата увольнения")]
    [DataType(DataType.Date)]
    public DateTime? DismissalDate { get; set; }

    [Range(0, 60)]
    [Display(Name = "Стаж, лет")]
    public int Experience { get; set; }

    [Display(Name = "Статус")]
    public DriverStatus Status { get; set; } = DriverStatus.Active;

    [Required]
    [Display(Name = "Перевозчик")]
    public int CarrierId { get; set; }

    [ForeignKey(nameof(CarrierId))]
    public Carrier? Carrier { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Навигационные свойства
    public ICollection<Trip> Trips { get; set; } = new List<Trip>();
    public ICollection<Refueling> Refuelings { get; set; } = new List<Refueling>();
    public ICollection<DriverVehicleAssignment> Assignments { get; set; } = new List<DriverVehicleAssignment>();
}
