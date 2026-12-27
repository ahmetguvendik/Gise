namespace Gise.Identity.Application.Users;

// "customer" herkesin varsayılan rolü, buradan yönetilmez.
public static class AssignableRoles
{
    public const string Organizer = "organizer";
    public const string GateStaff = "gate-staff";
    public const string Admin = "admin";

    public static readonly IReadOnlyList<string> All = [Organizer, GateStaff, Admin];

    public static bool Contains(string role) => All.Contains(role, StringComparer.Ordinal);
}
