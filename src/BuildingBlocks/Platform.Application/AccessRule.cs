namespace Platform.Application;

public sealed record AccessRule
{
    private AccessRule(bool requiresAccount, string? permission)
    {
        RequiresAccount = requiresAccount;
        Permission = permission;
    }

    public static AccessRule Anyone { get; } = new(false, null);

    public static AccessRule SignedIn { get; } = new(true, null);

    public bool RequiresAccount { get; }

    public string? Permission { get; }

    public static AccessRule WithPermission(string permission)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        return new AccessRule(true, permission);
    }
}
