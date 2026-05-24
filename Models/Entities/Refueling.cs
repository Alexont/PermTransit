using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PermTransit.Models.Entities;

/// <summary>
/// Заправка транспорта. Привязана к машине и водителю, опционально к рейсу.
/// </summary>
public class Refueling
{
    public int Id { get; set; }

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

    [Display(Name = "Рейс")]
    public int? TripId { get; set; }

    [ForeignKey(nameof(TripId))]
    public Trip? Trip { get; set; }

    [Required]
    [StringLength(150)]
    [Display(Name = "АЗС")]
    public string StationName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Дата и время заправки")]
    [DataType(DataType.DateTime)]
    public DateTime RefueledAt { get; set; }

    [Required]
    [Column(TypeName = "decimal(8,2)")]
    [Display(Name = "Литры")]
    public decimal Liters { get; set; }

    [Required]
    [Column(TypeName = "decimal(8,2)")]
    [Display(Name = "Цена за литр, ₽")]
    public decimal PricePerLiter { get; set; }

    [Range(0, 10_000_000)]
    [Column(TypeName = "decimal(12,2)")]
    [DisplayFormat(DataFormatString = "{0:0.##}", ApplyFormatInEditMode = true, ConvertEmptyStringToNull = false)]
    public decimal TotalCost { get; set; }

    [Range(0, 10_000_000)]
    [Display(Name = "Одометр, км")]
    public int OdometerKm { get; set; }
}
