using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PermTransit.Models.Entities;

/// <summary>
/// Остановка на маршруте. Привязана к конкретному маршруту и имеет порядковый номер
/// (для сортировки остановок от начала к концу) и географические координаты.
/// </summary>
public class RouteStop
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Маршрут")]
    public int RouteId { get; set; }

    [ForeignKey(nameof(RouteId))]
    public Route? Route { get; set; }

    [Required]
    [StringLength(150)]
    [Display(Name = "Название остановки")]
    public string Name { get; set; } = string.Empty;

    [Range(0, 500)]
    [Display(Name = "Порядковый номер")]
    public int OrderIndex { get; set; }

    [Column(TypeName = "decimal(10,7)")]
    [Display(Name = "Широта")]
    public decimal Latitude { get; set; }

    [Column(TypeName = "decimal(10,7)")]
    [Display(Name = "Долгота")]
    public decimal Longitude { get; set; }

    [Range(0, 600)]
    [Display(Name = "Время от начала, мин")]
    public int EstArrivalFromStartMin { get; set; }
}
