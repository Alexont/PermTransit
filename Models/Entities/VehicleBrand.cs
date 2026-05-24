using System.ComponentModel.DataAnnotations;

namespace PermTransit.Models.Entities;

/// <summary>
/// Марка транспортного средства (справочник). Например: ЛиАЗ, НефАЗ, МАЗ, ПАЗ.
/// </summary>
public class VehicleBrand
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    [Display(Name = "Марка")]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Страна производителя")]
    public string? Country { get; set; }

    // Навигационное свойство
    public ICollection<VehicleModel> Models { get; set; } = new List<VehicleModel>();
}
