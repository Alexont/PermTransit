using System.ComponentModel.DataAnnotations;

namespace PermTransit.Models.Enums;

public enum VehicleStatus
{
    [Display(Name = "В эксплуатации")]
    Active = 0,

    [Display(Name = "В ремонте")]
    Repair = 1,

    [Display(Name = "Списан")]
    Decommissioned = 2
}
