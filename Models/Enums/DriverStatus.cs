using System.ComponentModel.DataAnnotations;

namespace PermTransit.Models.Enums;

public enum DriverStatus
{
    [Display(Name = "Работает")]
    Active = 0,

    [Display(Name = "В отпуске")]
    OnVacation = 1,

    [Display(Name = "Болен")]
    Sick = 2,

    [Display(Name = "Уволен")]
    Fired = 3
}
