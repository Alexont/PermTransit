using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PermTransit.Models.Entities;

/// <summary>
/// Закрепление водителя за транспортом — промежуточная таблица M:N с историей.
/// Один водитель может быть закреплён за несколькими машинами (в разное время),
/// одна машина — за несколькими водителями (по сменам или в разные периоды).
/// </summary>
public class DriverVehicleAssignment
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Водитель")]
    public int DriverId { get; set; }

    [ForeignKey(nameof(DriverId))]
    public Driver? Driver { get; set; }

    [Required]
    [Display(Name = "Транспорт")]
    public int VehicleId { get; set; }

    [ForeignKey(nameof(VehicleId))]
    public Vehicle? Vehicle { get; set; }

    [Required]
    [Display(Name = "Закреплён с")]
    [DataType(DataType.Date)]
    public DateTime AssignedFrom { get; set; }

    [Display(Name = "Закреплён по")]
    [DataType(DataType.Date)]
    public DateTime? AssignedTo { get; set; }

    [Display(Name = "Основной водитель")]
    public bool IsPrimary { get; set; }

    [StringLength(500)]
    [Display(Name = "Примечание")]
    public string? Notes { get; set; }
}
