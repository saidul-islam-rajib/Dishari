using System.Reflection;

namespace Platform.Support.Domain;

public static class SupportDomain
{
    public static Assembly Assembly { get; } = typeof(SupportDomain).Assembly;
}
