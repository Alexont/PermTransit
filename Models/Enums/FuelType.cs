using System.ComponentModel.DataAnnotations;

namespace PermTransit.Models.Enums;

public enum FuelType
{
    [Display(Name = "Дизель")]
    Diesel = 0,

    [Display(Name = "Газ (КПГ)")]
    Gas = 1,

    [Display(Name = "Бензин")]
    Petrol = 2,

    [Display(Name = "Электричество")]
    Electric = 3
}
