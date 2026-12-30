namespace FileUploaderServer.Services;

public static class AccountRoles
{
    public const string Administrator = "Administrator";
    public const string User = "User";
    public const string Guest = "Guest";
    public const string Uploaders = Administrator + "," + User;

    public static string Normalize(string? storedRoles)
    {
        var roles = (storedRoles ?? "").Split(';', StringSplitOptions.TrimEntries);

        if (roles.Contains(Administrator, StringComparer.OrdinalIgnoreCase))
            return Administrator;

        return roles.Contains(User, StringComparer.OrdinalIgnoreCase) ? User : Guest;
    }

    public static bool IsValid(string role) => role is Administrator or User or Guest;
}
