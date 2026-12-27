namespace Gise.Identity.Application.Auditing;

// gise-realm.json'daki enabledEventTypes ile birlikte değişmeli.
public static class SecurityEventTypes
{
    public const string Login = "LOGIN";

    public static readonly IReadOnlyList<string> All =
    [
        Login,
        "LOGIN_ERROR",
        "LOGOUT",
        "REGISTER",
        "UPDATE_PROFILE",
        "UPDATE_EMAIL",
        "VERIFY_EMAIL",
        "SEND_RESET_PASSWORD",
        "UPDATE_CREDENTIAL",
        "UPDATE_CREDENTIAL_ERROR",
        "REMOVE_CREDENTIAL",
        "REMOVE_CREDENTIAL_ERROR",
        "DELETE_ACCOUNT",
        "USER_DISABLED_BY_TEMPORARY_LOCKOUT",
        "USER_DISABLED_BY_PERMANENT_LOCKOUT"
    ];

    public static bool IsFailure(string type) => type.EndsWith("_ERROR", StringComparison.Ordinal);
}
