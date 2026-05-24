using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PermTransit.Models.Enums;

namespace PermTransit.Models.Entities;

/// <summary>
/// Рейс — конкретный выезд автобуса по маршруту в определённое время.
/// Центральная сущность оперативного учёта.
/// </summary>
public class Trip
{
    public int Id { get; set; }

    [Required]
    [StringLength(30)]
    [Display(Name = "Номер рейса")]
    public string TripNumber { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Маршрут")]
    public int RouteId { get; set; }

    [ForeignKey(nameof(RouteId))]
    public Route? Route { get; set; }

    [Required]
    [Display(Name = "Транспорт")]
    public int VehicleId { get; set; }

    [ForeignKey(nameof(VehicleId))]
    public Vehicle? Vehicle { get; set; }

    [Required]
    [Display(Name = "Водитель")]
    public int DriverId { get; set; }

    [ForeignKey(nameof(DriverId))]
    public Driver? Driver { get; set; }

    [Required]
    [Display(Name = "Плановое начало")]
    [DataType(DataType.DateTime)]
    public DateTime PlannedStartAt { get; set; }

    [Required]
    [Display(Name = "Плановое окончание")]
    [DataType(DataType.DateTime)]
    public DateTime PlannedEndAt { get; set; }

    [Display(Name = "Фактическое начало")]
    [DataType(DataType.DateTime)]
    public DateTime? ActualStartAt { get; set; }

    [Display(Name = "Фактическое окончание")]
    [DataType(DataType.DateTime)]
    public DateTime? ActualEndAt { get; set; }

    [Display(Name = "Статус")]
    public TripStatus Status { get; set; } = TripStatus.Planned;

    [Range(0, 1000, ErrorMessage = "Расстояние должно быть от 0 до 1000 км")]
    [Column(TypeName = "decimal(6,2)")]
    [Display(Name = "Пробег, км")]
    public decimal Distance { get; set; }

    [StringLength(500)]
    [Display(Name = "Примечание")]
    public string? Notes { get; set; }

    [Display(Name = "Создан")]
    public string? CreatedByUserId { get; set; }

    [ForeignKey(nameof(CreatedByUserId))]
    public ApplicationUser? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Навигационные свойства
    public ICollection<Refueling> Refuelings { get; set; } = new List<Refueling>();
}
