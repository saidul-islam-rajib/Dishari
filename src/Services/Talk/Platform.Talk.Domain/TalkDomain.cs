using System.Reflection;

namespace Platform.Talk.Domain;

public static class TalkDomain
{
    public static Assembly Assembly { get; } = typeof(TalkDomain).Assembly;
}
