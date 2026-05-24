using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PermTransit.Models.Enums;

namespace PermTransit.Models.Entities;

/// <summary>
/// Маршрут — последовательность остановок, по которой курсируют автобусы.
/// </summary>
public class Route
{
    public int Id { get; set; }

    [Required]
    [StringLength(10)]
    [Display(Name = "Номер")]
    public string Number { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    [Display(Name = "Наименование")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Тип маршрута")]
    public RouteType Type { get; set; } = RouteType.City;

    [Required]
    [StringLength(200)]
    [Display(Name = "Начальная точка")]
    public string StartPoint { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    [Display(Name = "Конечная точка")]
    public string EndPoint { get; set; } = string.Empty;

    [Range(0.01, 500, ErrorMessage = "Длина маршрута должна быть больше 0")]
    [Column(TypeName = "decimal(6,2)")]
    [Display(Name = "Длина, км")]
    public decimal LengthKm { get; set; }

    [Range(1, 600, ErrorMessage = "Время в пути должно быть от 1 минуты")]
    [Display(Name = "Время в пути, мин")]
    public int EstimatedDurationMin { get; set; }

    [Range(0.01, 10000, ErrorMessage = "Стоимость должна быть больше 0")]
    [Column(TypeName = "decimal(8,2)")]
    [Display(Name = "Стоимость проезда, ₽")]
    public decimal BaseFare { get; set; }

    [Display(Name = "Активен")]
    public bool IsActive { get; set; } = true;

    [Required]
    [Display(Name = "Перевозчик")]
    public int CarrierId { get; set; }

    [ForeignKey(nameof(CarrierId))]
    public Carrier? Carrier { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Навигационные свойства
    public ICollection<RouteStop> Stops { get; set; } = new List<RouteStop>();
    public ICollection<Trip> Trips { get; set; } = new List<Trip>();
}
