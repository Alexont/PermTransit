using System.ComponentModel.DataAnnotations;

namespace PermTransit.Models.Enums;

public enum RouteType
{
    [Display(Name = "Городской")]
    City = 0,

    [Display(Name = "Пригородный")]
    Suburban = 1,

    [Display(Name = "Экспресс")]
    Express = 2
}
