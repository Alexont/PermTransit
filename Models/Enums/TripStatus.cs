using System.ComponentModel.DataAnnotations;

namespace PermTransit.Models.Enums;

public enum TripStatus
{
    [Display(Name = "Запланирован")]
    Planned = 0,

    [Display(Name = "Выполняется")]
    InProgress = 1,

    [Display(Name = "Завершён")]
    Completed = 2,

    [Display(Name = "Отменён")]
    Cancelled = 3
}
