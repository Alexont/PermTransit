using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PermTransit.Models.Enums;

namespace PermTransit.Models.Entities;

/// <summary>
/// Транспортное средство (автобус) — конкретная машина с гос. номером.
/// </summary>
public class Vehicle
{
    public int Id { get; set; }

    [Required]
    [StringLength(20)]
    [Display(Name = "Гаражный номер")]
    public string GarageNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(15)]
    [Display(Name = "Гос. номер")]
    public string LicensePlate { get; set; } = string.Empty;

    [StringLength(17)]
    [Display(Name = "VIN")]
    public string? Vin { get; set; }

    [Required]
    [Display(Name = "Модель")]
    public int VehicleModelId { get; set; }

    [ForeignKey(nameof(VehicleModelId))]
    public VehicleModel? Model { get; set; }

    [Required]
    [Display(Name = "Перевозчик")]
    public int CarrierId { get; set; }

    [ForeignKey(nameof(CarrierId))]
    public Carrier? Carrier { get; set; }

    [Range(1980, 2100)]
    [Display(Name = "Год выпуска")]
    public int ProductionYear { get; set; }

    [Display(Name = "Дата ввода в эксплуатацию")]
    [DataType(DataType.Date)]
    public DateTime? CommissionDate { get; set; }

    [Range(0, 10_000_000)]
    [Display(Name = "Пробег, км")]
    public int OdometerKm { get; set; }

    [StringLength(20)]
    [Display(Name = "СТС №")]
    public string? StsNumber { get; set; }

    [StringLength(20)]
    [Display(Name = "№ полиса ОСАГО")]
    public string? InsuranceNumber { get; set; }

    [Display(Name = "Срок страховки")]
    [DataType(DataType.Date)]
    public DateTime? InsuranceExpiry { get; set; }

    [Display(Name = "Срок ТО")]
    [DataType(DataType.Date)]
    public DateTime? TechInspectionExpiry { get; set; }

    [Display(Name = "Статус")]
    public VehicleStatus Status { get; set; } = VehicleStatus.Active;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Навигационные свойства
    public ICollection<Trip> Trips { get; set; } = new List<Trip>();
    public ICollection<Refueling> Refuelings { get; set; } = new List<Refueling>();
    public ICollection<DriverVehicleAssignment> Assignments { get; set; } = new List<DriverVehicleAssignment>();
}
