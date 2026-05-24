namespace PermTransit.Models.Enums;

/// <summary>
/// Константы названий ролей для ASP.NET Core Identity.
/// Используются в [Authorize(Roles = UserRoles.Administrator)] и seed-е.
/// </summary>
public static class UserRoles
{
    public const string Driver = "Driver";
    public const string Dispatcher = "Dispatcher";
    public const string Administrator = "Administrator";
    public const string Manager = "Manager";

    public static readonly string[] All = { Driver, Dispatcher, Administrator, Manager };
}
