using System.Reflection;

namespace Platform.Tracking.Domain;

public static class TrackingDomain
{
    public static Assembly Assembly { get; } = typeof(TrackingDomain).Assembly;
}
