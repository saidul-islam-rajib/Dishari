using System.Reflection;

namespace Platform.Live.Domain;

public static class LiveDomain
{
    public static Assembly Assembly { get; } = typeof(LiveDomain).Assembly;
}
