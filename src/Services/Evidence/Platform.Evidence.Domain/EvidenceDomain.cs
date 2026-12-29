using System.Reflection;

namespace Platform.Evidence.Domain;

public static class EvidenceDomain
{
    public static Assembly Assembly { get; } = typeof(EvidenceDomain).Assembly;
}
