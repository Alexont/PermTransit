using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PermTransit.Models.Enums;

namespace PermTransit.Models.Entities;

/// <summary>
/// Модель транспортного средства (справочник). Например: ЛиАЗ 5292.65, НефАЗ 5299-10-32.
/// </summary>
public class VehicleModel
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Марка")]
    public int VehicleBrandId { get; set; }

    [ForeignKey(nameof(VehicleBrandId))]
    public VehicleBrand? Brand { get; set; }

    [Required]
    [StringLength(100)]
    [Display(Name = "Модель")]
    public string Name { get; set; } = string.Empty;

    //[Range(1, 300)]
    [Display(Name = "Общая вместимость (пасс.)")]
    public int Capacity { get; set; }

    //[Range(1, 200)]
    [Display(Name = "Мест для сидения")]
    public int SeatsCount { get; set; }

    [Display(Name = "Тип топлива")]
    public FuelType FuelType { get; set; } = FuelType.Diesel;

    [Range(0, 200)]
    [Column(TypeName = "decimal(6,2)")]
    [Display(Name = "Норма расхода, л/100км (Мощность, кВт)")]
    public decimal NormConsumption { get; set; }

    // Навигационное свойство
    public ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();
}
