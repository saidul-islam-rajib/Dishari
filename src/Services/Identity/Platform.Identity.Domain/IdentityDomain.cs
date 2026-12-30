using System.Reflection;

namespace Platform.Identity.Domain;

public static class IdentityDomain
{
    public static Assembly Assembly { get; } = typeof(IdentityDomain).Assembly;
}
